using System.IO;
using System.Threading;
using System.Windows.Threading;
using Serilog;

namespace Lueftungstool.Wpf.Services;

public interface IAutosaveService : IDisposable
{
    /// <summary>Startet den Autosave-Timer.</summary>
    void Start(Func<string> buildProjectJson);

    /// <summary>Stoppt den Timer (z.B. beim Schliessen).</summary>
    void Stop();

    /// <summary>Prüft ob ein Autosave-Recovery vorhanden ist.</summary>
    bool HasRecovery();

    /// <summary>Gibt den Pfad zur Recovery-Datei zurück.</summary>
    string? GetRecoveryPath();

    /// <summary>Löscht die Recovery-Datei (nach erfolgreichem Load oder bewusstem Verwerfen).</summary>
    void ClearRecovery();

    /// <summary>
    /// Schreibt die Sicherung sofort und wartet, bis sie liegt – für das Ende der
    /// Windows-Sitzung. Wirkt auch, wenn die automatische Sicherung ausgeschaltet ist.
    /// </summary>
    /// <returns><c>true</c>, wenn die Sicherung geschrieben ist.</returns>
    bool SichereJetzt(string json);
}

public class AutosaveService : IAutosaveService
{
    private readonly DispatcherTimer _timer;
    private Func<string>? _buildJson;

    // Reentrancy guard: 0 = idle, 1 = write in progress
    private int _writeInProgress;

    private readonly string _verzeichnis;
    private readonly string _pfad;

    private readonly bool _disabled;

    /// <param name="dispatcher">
    ///   Der UI-Dispatcher, auf dem der <see cref="DispatcherTimer"/> laufen soll.
    ///   Üblicherweise <c>Application.Current.Dispatcher</c>.
    /// </param>
    /// <param name="intervalMinutes">Autosave-Intervall in Minuten. 0 = deaktiviert.</param>
    public AutosaveService(Dispatcher dispatcher, int intervalMinutes = 2)
        : this(dispatcher, intervalMinutes, Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "v-calc"))
    {
    }

    /// <param name="dispatcher">Der UI-Dispatcher.</param>
    /// <param name="intervalMinutes">Intervall in Minuten; 0 = ausgeschaltet.</param>
    /// <param name="verzeichnis">Ordner der Sicherung – Tests legen sie nicht ins Benutzerprofil.</param>
    internal AutosaveService(Dispatcher dispatcher, int intervalMinutes, string verzeichnis)
    {
        _verzeichnis = verzeichnis;
        _pfad = Path.Combine(verzeichnis, "autosave.json");

        _disabled = intervalMinutes == 0;
        var interval = intervalMinutes > 0 ? TimeSpan.FromMinutes(intervalMinutes) : TimeSpan.FromMinutes(2);
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = interval
        };
        _timer.Tick += (_, _) => OnTick();
    }

    public void Start(Func<string> buildProjectJson)
    {
        if (_disabled) return;
        _buildJson = buildProjectJson;
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
    }

    /// <summary>
    /// Läuft auf dem UI-Thread (DispatcherTimer.Tick).
    /// JSON-Erzeugung hier (UI-Thread-sicher), Datei-Write im Hintergrund.
    /// </summary>
    private void OnTick()
    {
        // JSON auf dem UI-Thread erzeugen (greift auf ObservableCollections / ViewModels zu)
        string json;
        try
        {
            json = _buildJson?.Invoke() ?? string.Empty;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Autosave: JSON-Erzeugung fehlgeschlagen");
            return;
        }

        if (string.IsNullOrWhiteSpace(json))
            return;

        // Reentrancy: überspringen, falls vorheriger Write noch läuft
        if (Interlocked.CompareExchange(ref _writeInProgress, 1, 0) != 0)
        {
            Log.Debug("Autosave: vorheriger Write läuft noch, Tick übersprungen");
            return;
        }

        // Datei-Write im Hintergrund, damit die UI nicht blockiert
        _ = Task.Run(() =>
        {
            try
            {
                AtomicWrite(_verzeichnis, _pfad, json);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Autosave fehlgeschlagen");
            }
            finally
            {
                Interlocked.Exchange(ref _writeInProgress, 0);
            }
        });
    }

    /// <summary>
    /// Schreibt <paramref name="json"/> atomar in <paramref name="targetPath"/>:
    /// erst in eine temporäre Datei, dann atomares Ersetzen via File.Move.
    /// Stellt sicher, dass keine halb-geschriebene Zieldatei entsteht.
    /// </summary>
    public static void AtomicWrite(string directory, string targetPath, string json)
    {
        Directory.CreateDirectory(directory);
        var tmpPath = targetPath + ".tmp";
        try
        {
            File.WriteAllText(tmpPath, json, System.Text.Encoding.UTF8);
            File.Move(tmpPath, targetPath, overwrite: true);
        }
        catch
        {
            // Best-effort cleanup: temporäre Datei entfernen
            try { File.Delete(tmpPath); }
            catch (Exception cleanupEx) { Log.Debug(cleanupEx, "Autosave-Tempdatei konnte nicht gelöscht werden: {Path}", tmpPath); }
            throw;
        }
    }

    public bool SichereJetzt(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return false;

        _timer.Stop();

        // Eine laufende Sicherung im Hintergrund erst fertig schreiben lassen: Sie benutzt
        // dieselbe temporäre Datei und trüge einen älteren Stand.
        if (!SpinWait.SpinUntil(
                () => Interlocked.CompareExchange(ref _writeInProgress, 1, 0) == 0,
                TimeSpan.FromSeconds(3)))
        {
            Log.Warning("Sicherung beim Sitzungsende: vorheriger Schreibvorgang endet nicht");
            return false;
        }

        try
        {
            AtomicWrite(_verzeichnis, _pfad, json);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Sicherung beim Sitzungsende fehlgeschlagen");
            return false;
        }
        finally
        {
            Interlocked.Exchange(ref _writeInProgress, 0);
        }
    }

    public bool HasRecovery() => File.Exists(_pfad);

    public string? GetRecoveryPath() => HasRecovery() ? _pfad : null;

    public void ClearRecovery()
    {
        try { if (File.Exists(_pfad)) File.Delete(_pfad); }
        catch (Exception ex)
        {
            // Bleibt die Datei liegen, erscheint beim nächsten Start ein irreführender Recovery-Dialog.
            Log.Warning(ex, "Recovery-Datei konnte nicht gelöscht werden: {Path}", _pfad);
        }
    }

    public void Dispose() => Stop();
}
