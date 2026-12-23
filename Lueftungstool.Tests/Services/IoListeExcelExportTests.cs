using ClosedXML.Excel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.IO;

namespace Lueftungstool.Tests.Services;

/// <summary>Tests für <see cref="ExcelExportService.ExportIoListeExcel"/>.</summary>
public sealed class IoListeExcelExportTests : IDisposable
{
    private readonly string _path = Path.Combine(
        Path.GetTempPath(), $"vcalc-ioliste-{Guid.NewGuid():N}.xlsx");

    public void Dispose()
    {
        try { File.Delete(_path); } catch { }
    }

    private static IoEntry Entry(int nr, string tag, IoRichtung richtung, IoSignalTyp signal,
        bool deactivated = false) => new()
    {
        Nr = nr,
        Tag = tag,
        Bezeichnung = $"Punkt {nr}",
        Richtung = richtung,
        Signal = signal,
        Kategorie = IoKategorie.Sensor,
        Apparat = "Testgerät",
        IsDeactivated = deactivated,
    };

    [Fact]
    public void Export_SchreibtHeaderDatenUndSummenzeile()
    {
        var entries = new[]
        {
            Entry(1, "B-T1", IoRichtung.Eingang, IoSignalTyp.Analog),   // AI
            Entry(2, "A-V1", IoRichtung.Ausgang, IoSignalTyp.Analog),   // AO
            Entry(3, "B-X1", IoRichtung.Eingang, IoSignalTyp.Digital),  // DI
        };

        new ExcelExportService().ExportIoListeExcel(_path, "Anlage Test", entries);

        using var wb = new XLWorkbook(_path);
        var ws = wb.Worksheet("IO-Liste");

        Assert.Equal("I/O-Liste — Anlage Test", ws.Cell(1, 1).GetString());
        Assert.Contains("DI 1", ws.Cell(2, 1).GetString());
        Assert.Contains("AI 1", ws.Cell(2, 1).GetString());
        Assert.Contains("Total 3 aktiv", ws.Cell(2, 1).GetString());

        Assert.Equal("Tag", ws.Cell(4, 2).GetString());
        Assert.Equal("B-T1", ws.Cell(5, 2).GetString());
        Assert.Equal("AI", ws.Cell(5, 4).GetString());
        Assert.Equal("Aktiv", ws.Cell(5, 10).GetString());
        Assert.Equal("A-V1", ws.Cell(6, 2).GetString());
        Assert.Equal("B-X1", ws.Cell(7, 2).GetString());
    }

    [Fact]
    public void Export_DeaktivierteZaehlenNichtInSumme_BleibenAberSichtbar()
    {
        var entries = new[]
        {
            Entry(1, "B-T1", IoRichtung.Eingang, IoSignalTyp.Analog),
            Entry(2, "B-T2", IoRichtung.Eingang, IoSignalTyp.Analog, deactivated: true),
        };

        new ExcelExportService().ExportIoListeExcel(_path, "", entries);

        using var wb = new XLWorkbook(_path);
        var ws = wb.Worksheet("IO-Liste");

        Assert.Equal("I/O-Liste", ws.Cell(1, 1).GetString());
        Assert.Contains("Total 1 aktiv", ws.Cell(2, 1).GetString());

        // Deaktivierter Eintrag ist enthalten, markiert und durchgestrichen
        Assert.Equal("B-T2", ws.Cell(6, 2).GetString());
        Assert.Equal("Deaktiviert", ws.Cell(6, 10).GetString());
        Assert.True(ws.Cell(6, 2).Style.Font.Strikethrough);
    }
}
