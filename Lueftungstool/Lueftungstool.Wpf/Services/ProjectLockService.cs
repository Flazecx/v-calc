using Serilog;
using System;
using System.IO;
using System.Text;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Exklusiv-Lock für geöffnete Projektdateien über eine Sidecar-Datei
/// (<c>&lt;projekt&gt;.lock</c>). Verhindert stillen Datenverlust, wenn zwei
/// Instanzen dieselbe <c>.vcalc</c>-Datei öffnen (last-write-wins).
/// <para>
/// Die Lock-Datei wird mit <see cref="FileOptions.DeleteOnClose"/> gehalten:
/// Das Betriebssystem gibt sie auch bei einem Absturz der App automatisch
/// frei und löscht sie — verwaiste Locks durch Stromausfall werden beim
/// nächsten Öffnen erkannt (Datei existiert, ist aber nicht mehr gesperrt)
/// und übernommen.
/// </para>
/// </summary>
public sealed class ProjectLockService : IDisposable
{
    private FileStream? _lockStream;

    /// <summary>Pfad der aktuell gesperrten Projektdatei (null = kein Lock).</summary>
    public string? LockedPath { get; private set; }

    public static string GetLockPath(string projectPath) => projectPath + ".lock";

    /// <summary>
    /// Versucht, das Lock für <paramref name="projectPath"/> zu übernehmen.
    /// Ein evtl. zuvor gehaltenes Lock wird freigegeben.
    /// </summary>
    /// <param name="projectPath">Pfad der Projektdatei.</param>
    /// <param name="holderInfo">
    /// Bei Misserfolg: Beschreibung des Lock-Inhabers (Benutzer/Maschine/Zeit),
    /// sofern lesbar; sonst leer.
    /// </param>
    /// <returns>True, wenn das Lock gehalten wird; false, wenn eine andere Instanz es hält.</returns>
    public bool TryAcquire(string projectPath, out string holderInfo)
    {
        holderInfo = string.Empty;
        Release();

        var lockPath = GetLockPath(projectPath);

        // Zwei Versuche: Existiert eine verwaiste Lock-Datei (z. B. Stromausfall),
        // schlägt CreateNew fehl, das Löschen gelingt aber → einmal nachfassen.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                var stream = new FileStream(
                    lockPath,
                    FileMode.CreateNew,
                    FileAccess.ReadWrite,
                    FileShare.Read, // andere Instanz darf den Inhaber lesen
                    bufferSize: 4096,
                    FileOptions.DeleteOnClose);

                var info = $"{Environment.UserName}@{Environment.MachineName} seit {DateTime.Now:dd.MM.yyyy HH:mm}";
                var bytes = Encoding.UTF8.GetBytes(info);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();

                _lockStream = stream;
                LockedPath = projectPath;
                return true;
            }
            catch (IOException)
            {
                if (attempt == 0 && TryDeleteStaleLock(lockPath))
                    continue; // verwaist → übernommen, erneut anlegen

                holderInfo = TryReadHolderInfo(lockPath);
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                // Schreibgeschütztes Verzeichnis o. ä. — Locking nicht erzwingbar,
                // das Öffnen aber nicht blockieren.
                Log.Warning("Projekt-Lock konnte nicht angelegt werden (Zugriff verweigert): {Path}", lockPath);
                return true;
            }
        }

        return false;
    }

    /// <summary>Gibt das aktuell gehaltene Lock frei (no-op ohne Lock).</summary>
    public void Release()
    {
        try
        {
            _lockStream?.Dispose(); // DeleteOnClose entfernt die Datei
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Projekt-Lock konnte nicht sauber freigegeben werden: {Path}", LockedPath);
        }
        finally
        {
            _lockStream = null;
            LockedPath = null;
        }
    }

    public void Dispose() => Release();

    private static bool TryDeleteStaleLock(string lockPath)
    {
        try
        {
            File.Delete(lockPath); // wirft, solange eine andere Instanz die Datei hält
            Log.Information("Verwaiste Projekt-Lock-Datei übernommen: {Path}", lockPath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string TryReadHolderInfo(string lockPath)
    {
        try
        {
            // FileShare.Delete ist Pflicht: die Lock-Datei ist mit DeleteOnClose
            // geöffnet, ohne Delete-Sharing verweigert Windows jeden weiteren Open.
            using var stream = new FileStream(
                lockPath, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd().Trim();
        }
        catch
        {
            return string.Empty;
        }
    }
}
