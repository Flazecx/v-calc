using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Schema-Vorlagen: Basic-Vorlage, Store-Roundtrip, Anwenden/Capturen
/// sowie der Symbol-Bibliothek-Roundtrip.
/// </summary>
public class SchemaTemplateTests : IDisposable
{
    private readonly string _templateFile = Path.Combine(Path.GetTempPath(), $"vcalc-test-vorlagen-{Guid.NewGuid():N}.json");
    private readonly string _symbolFile = Path.Combine(Path.GetTempPath(), $"vcalc-test-symbole-{Guid.NewGuid():N}.json");

    public SchemaTemplateTests()
    {
        SchemaTemplateStore.OverrideFilePath = _templateFile;
        SchemaSymbolStore.OverrideFilePath = _symbolFile;
    }

    public void Dispose()
    {
        SchemaTemplateStore.OverrideFilePath = null;
        SchemaSymbolStore.OverrideFilePath = null;
        if (File.Exists(_templateFile)) File.Delete(_templateFile);
        if (File.Exists(_symbolFile)) File.Delete(_symbolFile);
    }

    // ── Basic-Vorlage ───────────────────────────────────────────────────────

    [Fact]
    public void BasicTemplate_EntsprichtDerAssistentenKette()
    {
        var basic = SchemaTemplateStore.BuildBasicTemplate();

        Assert.True(basic.IsBuiltIn);
        Assert.Equal("Basic", basic.Name);
        Assert.True(basic.WrgEnabled);
        Assert.True(basic.FrostschutzEnabled);

        // Standardkette des Assistenten: WSG, SD, Filter | Vent, LE, SD | Filter, Vent | SD, Regenhut
        var typen = basic.Devices.Select(d => d.Typ).ToList();
        Assert.Equal(new[]
        {
            ApparatTyp.Wetterschutzgitter,
            ApparatTyp.Schalldaempfer,
            ApparatTyp.Filter,
            ApparatTyp.Ventilator,
            ApparatTyp.Lufterhitzer,
            ApparatTyp.Schalldaempfer,
            ApparatTyp.Filter,
            ApparatTyp.Ventilator,
            ApparatTyp.Schalldaempfer,
            ApparatTyp.Regenhut,
        }, typen);
    }

    [Fact]
    public void LoadAllWithBasic_BasicIstImmerErsterEintrag()
    {
        SchemaTemplateStore.SaveAll(new List<SchemaTemplateDto>
        {
            new() { Name = "Intern A" },
        });

        var all = SchemaTemplateStore.LoadAllWithBasic();

        Assert.True(all.Count >= 2);
        Assert.True(all[0].IsBuiltIn);
        Assert.Equal("Basic", all[0].Name);
        Assert.Equal("Intern A", all[1].Name);
    }

    [Fact]
    public void Store_Roundtrip_ErhaeltVorlagenOhneBuiltIns()
    {
        var eigene = new SchemaTemplateDto
        {
            Name = "Intern B",
            WrgEnabled = true,
            Devices = { new DeviceDto { Medium = Medium.Zuluft, Typ = ApparatTyp.Ventilator, RegelTyp = "X" } },
        };
        // Built-in darf nie in der Datei landen — auch wenn er hineingereicht wird.
        SchemaTemplateStore.SaveAll(new List<SchemaTemplateDto> { SchemaTemplateStore.BuildBasicTemplate(), eigene });

        var geladen = SchemaTemplateStore.LoadAll();

        var one = Assert.Single(geladen);
        Assert.Equal("Intern B", one.Name);
        Assert.Single(one.Devices);
        Assert.Equal(ApparatTyp.Ventilator, one.Devices[0].Typ);
    }

    // ── Anwenden + Capturen über das SchemaViewModel ───────────────────────

    [Fact]
    public void ApplySchemaTemplate_BautKetteUndWrgAuf()
    {
        var schema = new AnlageViewModel().Schema;
        var basic = SchemaTemplateStore.BuildBasicTemplate();

        schema.ApplySchemaTemplate(basic, replaceExisting: true);

        Assert.Equal(basic.Devices.Count, schema.Devices.Count);
        Assert.True(schema.WrgEnabled);
        Assert.Equal(SchemaTemplateStore.BasicId, schema.ActiveTemplateId);
        // Geräte laufen über den normalen Add-Pfad → Parameter-Defaults sind gefüllt.
        Assert.Contains(schema.Devices, d => d.Params.Count > 0);
        // Nach dem Batch keinen Auto-Edit-Trigger hinterlassen (kein „Apparat bearbeiten"-Popup).
        Assert.Null(schema.LastAddedDevice);
        Assert.False(schema.SuppressNewDeviceAutoEdit);
    }

    [Fact]
    public void ApplyAnlageTemplate_OeffnetKeinenBearbeitenDialogJeApparat()
    {
        var schema = new AnlageViewModel().Schema;
        // Die View öffnet den Dialog, sobald LastAddedDevice gesetzt wird und die Unterdrückung aus ist.
        int dialogAusloeser = 0;
        schema.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SchemaViewModel.LastAddedDevice)
                && schema.LastAddedDevice != null && !schema.SuppressNewDeviceAutoEdit)
                dialogAusloeser++;
        };

        schema.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Plattentauscher,
            Heizen = true,
            Kuehlen = true,
            Frostschutz = true,
            ReplaceExisting = true,
        });

        Assert.NotEmpty(schema.Devices);
        Assert.Equal(0, dialogAusloeser);
        Assert.Null(schema.LastAddedDevice);
        Assert.False(schema.SuppressNewDeviceAutoEdit);
    }

    [Fact]
    public void CaptureTemplate_LiefertKetteOhneProjektSpezifika()
    {
        var schema = new AnlageViewModel().Schema;
        schema.ApplySchemaTemplate(SchemaTemplateStore.BuildBasicTemplate(), replaceExisting: true);

        var capture = schema.CaptureTemplate("Meine Vorlage");

        Assert.Equal("Meine Vorlage", capture.Name);
        Assert.False(capture.IsBuiltIn);
        Assert.Equal(schema.Devices.Count, capture.Devices.Count);
        Assert.All(capture.Devices, d => Assert.Null(d.LinkId));
        Assert.All(capture.Devices, d => Assert.Equal(0, d.Id));
    }

    // ── Symbol-Bibliothek ──────────────────────────────────────────────────

    [Fact]
    public void SymbolStore_Roundtrip_ErhaeltGeometrie()
    {
        var symbol = new SchemaSymbolDto
        {
            Name = "Drosselklappe",
            BlockName = "Drosselklappe-A001XYZ",
            Symbol = new HvacSymbolData
            {
                ViewBoxWidth = 10,
                ViewBoxHeight = 5,
                Lines = { new SymbolLine(new Point(0, 0), new Point(10, 5)) },
                Arcs = { new SymbolArc(new Point(5, 2.5), 2, 2, 0, 360) },
                Texts = { new SymbolText(new Point(5, 2), "M", 1.2, SymbolTextAnchor.MiddleCenter) },
            },
        };

        SchemaSymbolStore.SaveAll(new List<SchemaSymbolDto> { symbol });
        var geladen = SchemaSymbolStore.LoadAll();

        var one = Assert.Single(geladen);
        Assert.Equal("Drosselklappe-A001XYZ", one.BlockName);
        Assert.NotNull(one.Symbol);
        Assert.Equal(10, one.Symbol!.ViewBoxWidth);
        var line = Assert.Single(one.Symbol.Lines);
        Assert.Equal(new Point(10, 5), line.End);
        var arc = Assert.Single(one.Symbol.Arcs);
        Assert.Equal(360, arc.SweepAngleDeg);
        var text = Assert.Single(one.Symbol.Texts);
        Assert.Equal("M", text.Text);
        Assert.Equal(SymbolTextAnchor.MiddleCenter, text.Anchor);
    }
}
