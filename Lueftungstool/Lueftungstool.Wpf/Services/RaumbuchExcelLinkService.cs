using ClosedXML.Excel;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Eine editierbare Zeile des Raumbuch-Round-Trip-Sheets. Nur die zurücksync­baren
/// Felder; berechnete/Dropdown-Spalten sind im Excel schreibgeschützt und werden
/// hier nicht gelesen.
/// </summary>
public sealed class RaumbuchExcelRow
{
    public string RoomId = "";
    public string Raumnummer = "";
    public string Bezeichnung = "";
    public string Nutzung = "";
    public string Geschoss = "";
    public string Bereich = "";
    public double Flaeche_m2;
    public int Personen;
    public double Raumvolumen_m3;
    public double Luftwechsel_1h;
    public double VdotPerPerson_m3h;
    public double VdotPerArea_m3h;
    public double LH_dBA;
    public double DeltaT_SupIda_K;
}

/// <summary>
/// Raumbuch ↔ Excel-Round-Trip: exportiert die Tabelle in eine .xlsx, öffnet sie
/// mit dem Standardprogramm (Excel) und überwacht die Datei. Beim Speichern in
/// Excel werden die Zeilen erneut eingelesen und über <see cref="RowsSaved"/> auf
/// dem UI-Thread zurückgemeldet. Berechnete Spalten und der RoomId-Schlüssel sind
/// im Sheet gesperrt.
/// </summary>
public sealed class RaumbuchExcelLinkService : IDisposable
{
    // Spaltenüberschriften — zugleich Schlüssel beim Wiedereinlesen.
    private const string ColRoomId      = "RoomId";
    private const string ColRaumNr      = "Raum-Nr.";
    private const string ColName        = "Bezeichnung";
    private const string ColNutzung     = "Nutzung";
    private const string ColGeschoss    = "Geschoss";
    private const string ColBereich     = "Bereich";
    private const string ColFlaeche     = "Fläche [m²]";
    private const string ColPersonen    = "Personen";
    private const string ColVolumen     = "Raumvolumen [m³]";
    private const string ColAch         = "Luftwechsel [1/h]";
    private const string ColVPerson     = "V̇/Person [m³/h]";
    private const string ColVFlaeche    = "V̇/Fläche [m³/(h·m²)]";
    private const string ColLH          = "LH [dB(A)]";
    private const string ColDeltaT      = "ΔT (SUP–IDA) [K]";
    // Nur-Info (gesperrt, nicht zurückgesynct):
    private const string ColRlq         = "RLQ-Stufe";
    private const string ColAktivitaet  = "Aktivität";
    private const string ColQvGewaehlt  = "V̇ gewählt [m³/h]";

    private FileSystemWatcher? _watcher;
    private Timer? _debounce;
    private string? _path;

    /// <summary>Wird nach dem Speichern in Excel auf dem UI-Thread mit den gelesenen Zeilen aufgerufen.</summary>
    public event Action<IReadOnlyList<RaumbuchExcelRow>>? RowsSaved;

    public bool IsLinked => _watcher != null;
    public string? FilePath => _path;

    /// <summary>Exportiert das Raumbuch, öffnet es in Excel und startet die Überwachung.</summary>
    public void OpenAndLink(string anlageId, IReadOnlyList<RoomRowViewModel> rooms)
    {
        Unlink();

        var dir = Path.Combine(Path.GetTempPath(), "v-calc", "raumbuch-link");
        Directory.CreateDirectory(dir);
        var safeId = string.IsNullOrWhiteSpace(anlageId) ? "default" : anlageId;
        _path = Path.Combine(dir, $"Raumbuch-{safeId}.xlsx");

        try
        {
            Export(_path, rooms);
        }
        catch (IOException)
        {
            // Datei ist bereits in Excel geöffnet und gesperrt — dann nicht neu
            // schreiben (der aktuelle Excel-Inhalt bleibt), nur Fenster fokussieren.
        }

        _debounce = new Timer(OnDebounceTick, null, Timeout.Infinite, Timeout.Infinite);
        _watcher = new FileSystemWatcher(dir, Path.GetFileName(_path))
        {
            // Excel schreibt beim Speichern oft in eine Temp-Datei und benennt um —
            // deshalb Änderungen, Umbenennungen und (Neu-)Anlegen beobachten.
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
            EnableRaisingEvents = true,
        };
        _watcher.Changed += OnFsEvent;
        _watcher.Created += OnFsEvent;
        _watcher.Renamed += OnFsEvent;

        Process.Start(new ProcessStartInfo { FileName = _path, UseShellExecute = true });
    }

    public void Unlink()
    {
        if (_watcher != null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Changed -= OnFsEvent;
            _watcher.Created -= OnFsEvent;
            _watcher.Renamed -= OnFsEvent;
            _watcher.Dispose();
            _watcher = null;
        }
        _debounce?.Dispose();
        _debounce = null;
    }

    public void Dispose() => Unlink();

    // ── Überwachung ─────────────────────────────────────────────────────────

    private void OnFsEvent(object sender, FileSystemEventArgs e)
        // Mehrere Roh-Events pro Speichervorgang → entprellen.
        => _debounce?.Change(400, Timeout.Infinite);

    private void OnDebounceTick(object? state)
    {
        if (_path is null || !TryRead(_path, out var rows))
            return;

        // Auf den UI-Thread zurück, dort das ViewModel aktualisieren.
        Application.Current?.Dispatcher.Invoke(() => RowsSaved?.Invoke(rows));
    }

    private static bool TryRead(string path, out List<RaumbuchExcelRow> rows)
    {
        rows = new List<RaumbuchExcelRow>();
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                // FileShare.ReadWrite: lesen, während Excel die Datei geöffnet hält.
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var wb = new XLWorkbook(fs);
                rows = ReadRows(wb);
                return true;
            }
            catch (IOException)
            {
                Thread.Sleep(250); // Datei kurz gesperrt (Excel schreibt) → erneut versuchen
            }
            catch (Exception)
            {
                return false; // defektes/halb geschriebenes Sheet: nächstes Speichern abwarten
            }
        }
        return false;
    }

    // ── Lesen ───────────────────────────────────────────────────────────────

    /// <summary>Öffentlich für Tests: liest ein Round-Trip-Sheet direkt aus einer Datei.</summary>
    public static IReadOnlyList<RaumbuchExcelRow> Read(string path)
    {
        using var wb = new XLWorkbook(path);
        return ReadRows(wb);
    }

    private static List<RaumbuchExcelRow> ReadRows(XLWorkbook wb)
    {
        var result = new List<RaumbuchExcelRow>();
        var ws = wb.Worksheets.FirstOrDefault();
        var header = ws?.FirstRowUsed();
        if (ws is null || header is null) return result;

        // Header-Text → Spaltennummer (tolerant gegenüber Umsortierung in Excel).
        var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in header.CellsUsed())
        {
            var name = cell.GetString().Trim();
            if (name.Length > 0 && !col.ContainsKey(name))
                col[name] = cell.Address.ColumnNumber;
        }
        if (!col.ContainsKey(ColRoomId)) return result; // ohne Schlüssel kein Rücksync

        int firstData = header.RowNumber() + 1;
        int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;

        for (int r = firstData; r <= lastRow; r++)
        {
            var row = ws.Row(r);
            if (row.IsEmpty()) continue;

            string S(string c) => col.TryGetValue(c, out var i) ? row.Cell(i).GetString().Trim() : "";
            double D(string c) => col.TryGetValue(c, out var i) && row.Cell(i).TryGetValue<double>(out var d) ? d : 0;
            int I(string c) => col.TryGetValue(c, out var i) && row.Cell(i).TryGetValue<int>(out var v) ? v : (int)Math.Round(D(c));

            // Zeile ohne jeglichen Inhalt (nur Formatierung) überspringen.
            if (string.IsNullOrWhiteSpace(S(ColRoomId)) && string.IsNullOrWhiteSpace(S(ColName))
                && string.IsNullOrWhiteSpace(S(ColNutzung)))
                continue;

            result.Add(new RaumbuchExcelRow
            {
                RoomId = S(ColRoomId),
                Raumnummer = S(ColRaumNr),
                Bezeichnung = S(ColName),
                Nutzung = S(ColNutzung),
                Geschoss = S(ColGeschoss),
                Bereich = S(ColBereich),
                Flaeche_m2 = D(ColFlaeche),
                Personen = I(ColPersonen),
                Raumvolumen_m3 = D(ColVolumen),
                Luftwechsel_1h = D(ColAch),
                VdotPerPerson_m3h = D(ColVPerson),
                VdotPerArea_m3h = D(ColVFlaeche),
                LH_dBA = D(ColLH),
                DeltaT_SupIda_K = D(ColDeltaT),
            });
        }
        return result;
    }

    // ── Schreiben ───────────────────────────────────────────────────────────

    /// <summary>Öffentlich für Tests: schreibt das Round-Trip-Sheet (RoomId-Schlüssel gesperrt/versteckt,
    /// Eingabespalten entsperrt, berechnete Spalten gesperrt).</summary>
    public static void Export(string path, IReadOnlyList<RoomRowViewModel> rooms)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Raumbuch");

        var editable = new[]
        {
            ColRaumNr, ColName, ColNutzung, ColGeschoss, ColBereich, ColFlaeche, ColPersonen,
            ColVolumen, ColAch, ColVPerson, ColVFlaeche, ColLH, ColDeltaT,
        };
        var info = new[] { ColRlq, ColAktivitaet, ColQvGewaehlt };
        var headers = new[] { ColRoomId }.Concat(editable).Concat(info).ToArray();

        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        for (int row = 0; row < rooms.Count; row++)
        {
            var r = rooms[row];
            int x = row + 2;
            int c = 1;
            void Put(XLCellValue val, bool locked)
            {
                var cell = ws.Cell(x, c++);
                cell.Value = val;
                cell.Style.Protection.Locked = locked;
                if (locked) cell.Style.Fill.BackgroundColor = XLColor.WhiteSmoke;
            }

            Put(r.RoomId, locked: true);                 // Schlüssel — nicht editierbar
            Put(r.Raumnummer ?? "", false);
            Put(r.Name ?? "", false);
            Put(r.Nutzung ?? "", false);
            Put(r.Geschoss ?? "", false);
            Put(r.Bereich ?? "", false);
            Put(r.Area_m2, false);
            Put(r.Persons, false);
            Put(r.RoomVolume_m3, false);
            Put(r.Ach_1h, false);
            Put(r.VdotPerPerson_m3h, false);
            Put(r.VdotPerArea_m3h, false);
            Put(r.LH_dBA, false);
            Put(r.DeltaT_SupIda_K, false);
            Put((int)r.AirQualityCategory, locked: true); // Info
            Put(r.PersonenAktivitaet ?? "", locked: true);   // gewählte Zeile der Personendaten
            Put(r.Qv_m3h, locked: true);
        }

        ws.Column(1).Hide(); // RoomId verstecken
        ws.Columns().AdjustToContents();
        if (rooms.Count > 0)
            ws.Range(1, 1, rooms.Count + 1, headers.Length).SetAutoFilter();

        // Blattschutz ohne Passwort: gesperrte Zellen sind schreibgeschützt,
        // entsperrte Eingabezellen bleiben editierbar.
        ws.Protect()
          .AllowElement(XLSheetProtectionElements.SelectLockedCells)
          .AllowElement(XLSheetProtectionElements.SelectUnlockedCells)
          .AllowElement(XLSheetProtectionElements.AutoFilter);

        wb.SaveAs(path);
    }
}
