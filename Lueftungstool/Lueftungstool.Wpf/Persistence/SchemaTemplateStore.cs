using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Wpf.Persistence;

/// <summary>
/// Eine benannte Schema-Vorlage: Gerätekette + WRG-/Frostschutz-/Anlagenart-Einstellungen.
/// „Basic" (IsBuiltIn) wird zur Laufzeit aus dem <see cref="AnlageTemplateBuilder"/> erzeugt
/// und nie in die Datei geschrieben; eigene Vorlagen entstehen über den „+"-Button im Schema.
/// Bewusst ohne projektspezifische Teile (Positionen, LinkIds, IoPoints, RoomLinks).
/// </summary>
public sealed class SchemaTemplateDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public bool IsBuiltIn { get; set; }

    public AnlagenArt AnlagenArt { get; set; } = AnlagenArt.ZuUndAbluft;

    public bool WrgEnabled { get; set; }
    public WrgTyp SelectedWrgTyp { get; set; } = WrgTyp.Plattentauscher;
    public string WrgEpsT_text { get; set; } = "75";
    public string WrgEpsX_text { get; set; } = "0";

    public bool FrostschutzEnabled { get; set; } = true;
    public string FrostLimit_C_text { get; set; } = "3.0";

    public List<DeviceDto> Devices { get; set; } = new();
}

/// <summary>
/// App-weiter Vorlagen-Speicher (Muster <see cref="NutzungsdatenStore"/>):
/// %AppData%\v-calc\schema-vorlagen.json. Enthält nur die benutzerdefinierten
/// Vorlagen; „Basic" liefert <see cref="LoadAllWithBasic"/> immer als ersten Eintrag.
/// </summary>
public static class SchemaTemplateStore
{
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    /// <summary>Id der eingebauten „Basic"-Vorlage (stabil über Neustarts).</summary>
    public const string BasicId = "basic";

    /// <summary>Nur für Tests: Speicherpfad umbiegen (null = Standard).</summary>
    public static string? OverrideFilePath { get; set; }

    public static string FilePath
    {
        get
        {
            if (OverrideFilePath is { } o) return o;
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "v-calc");
            return Path.Combine(dir, "schema-vorlagen.json");
        }
    }

    public static List<SchemaTemplateDto> LoadAll()
    {
        try
        {
            var file = FilePath;
            if (!File.Exists(file)) return new();

            var json = File.ReadAllText(file);
            var list = JsonSerializer.Deserialize<List<SchemaTemplateDto>>(json, _json) ?? new();
            // Eingebaute Einträge gehören nicht in die Datei — defensiv herausfiltern.
            list.RemoveAll(t => t.IsBuiltIn || t.Id == BasicId);
            return list;
        }
        catch
        {
            return new();
        }
    }

    public static void SaveAll(List<SchemaTemplateDto> templates)
    {
        var file = FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        var json = JsonSerializer.Serialize(templates.Where(t => !t.IsBuiltIn).ToList(), _json);
        File.WriteAllText(file, json);
    }

    /// <summary>„Basic" + gespeicherte eigene Vorlagen (Reihenfolge der Chips im Schema).</summary>
    public static List<SchemaTemplateDto> LoadAllWithBasic()
    {
        var result = new List<SchemaTemplateDto> { BuildBasicTemplate() };
        result.AddRange(LoadAll());
        return result;
    }

    /// <summary>
    /// Hersteller-Vorlage „Basic": die Standardkette des Schnellstart-Assistenten
    /// (WRG Plattentauscher, Heizen, Frostschutz) — Parameter bleiben leer und werden
    /// beim Anwenden aus den Typ-Defaults (APPARAT_FELDER) gefüllt.
    /// </summary>
    public static SchemaTemplateDto BuildBasicTemplate()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Plattentauscher,
            Heizen = true,
            Kuehlen = false,
            Befeuchten = false,
            Umluft = false,
            Frostschutz = true,
        });

        return new SchemaTemplateDto
        {
            Id = BasicId,
            Name = "Basic",
            IsBuiltIn = true,
            AnlagenArt = AnlagenArt.ZuUndAbluft,
            WrgEnabled = plan.WrgEnabled,
            SelectedWrgTyp = plan.WrgTyp,
            FrostschutzEnabled = plan.FrostschutzEnabled,
            Devices = plan.Devices
                .Select(spec => new DeviceDto
                {
                    Medium = spec.Medium,
                    Typ = spec.Typ,
                    RegelTyp = spec.RegelTyp,
                })
                .ToList(),
        };
    }
}
