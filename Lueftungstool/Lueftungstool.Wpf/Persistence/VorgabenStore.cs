using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Lueftungstool.Wpf.Persistence;

/// <summary>Eine Stufe der Richtgeschwindigkeit in Luftleitungen.</summary>
public sealed class RichtgeschwindigkeitDto
{
    /// <summary>Obere Grenze des Volumenstroms in m³/h; leer = gilt für alles darüber.</summary>
    public double? BisVdot_m3h { get; set; }

    /// <summary>Richtgeschwindigkeit in m/s.</summary>
    public double? VMax_mps { get; set; }
}

/// <summary>Aussenluft-Raten einer Raumluft-Stufe (1–4).</summary>
public sealed class LuftrateDto
{
    public int Stufe { get; set; }
    public double? JePerson_m3h { get; set; }
    public double? JeFlaeche_m3hm2 { get; set; }
}

/// <summary>Eigene Grenzwerte für die thermische Behaglichkeit; leer = kein Grenzwert.</summary>
public sealed class BehaglichkeitsGrenzenDto
{
    public double? PpdMax_Pct { get; set; }
    public double? PmvBetragMax { get; set; }
    public double? ZugluftMax_Pct { get; set; }
    public double? TemperaturgradientMax_Pct { get; set; }
    public double? FussbodenMax_Pct { get; set; }
    public double? StrahlungsasymmetrieMax_Pct { get; set; }
}

/// <summary>Eigene Richtwerte für die Rückwärmzahl der Wärmerückgewinnung; leer = kein Richtwert.</summary>
public sealed class WrgRichtwerteDto
{
    public double? Kreislaufverbund_Pct { get; set; }
    public double? UebrigeSysteme_Pct { get; set; }
}

/// <summary>
/// Eigene Rechenwerte für Formstücke und das Leitungsnetz; leer = Startwert des Programms.
/// </summary>
public sealed class LeitungsnetzVorgabenDto
{
    /// <summary>ζ eines 90°-Bogens (rund).</summary>
    public double? ZetaBogen90 { get; set; }

    /// <summary>ζ eines T-Stücks im abzweigenden Ast.</summary>
    public double? ZetaTAbzweig { get; set; }

    /// <summary>ζ eines T-Stücks im gerade durchgehenden Ast.</summary>
    public double? ZetaTDurchgang { get; set; }

    /// <summary>Druckverlust je Luftauslass in Pa.</summary>
    public double? AuslassDp_Pa { get; set; }

    /// <summary>Obergrenze des Druckgefälles für den Dimensionsvorschlag in Pa/m.</summary>
    public double? RMax_PaProM { get; set; }
}

/// <summary>Titel eines BKP-Kapitels für die Ausschreibung.</summary>
public sealed class BkpTitelDto
{
    /// <summary>BKP-Nummer, wie sie an den Positionen steht (z. B. «244.1»).</summary>
    public string Code { get; set; } = "";

    public string Titel { get; set; } = "";
}

public sealed class VorgabenDto
{
    public string FileType { get; set; } = "Vorgaben";

    /// <summary>
    /// Stufen der Richtgeschwindigkeit. null = nie angepasst, es gelten die Startwerte des
    /// Programms; eine leere Liste = bewusst kein Richtwert.
    /// </summary>
    public List<RichtgeschwindigkeitDto>? Richtgeschwindigkeiten { get; set; }

    public List<LuftrateDto> Luftraten { get; set; } = new();
    public BehaglichkeitsGrenzenDto Behaglichkeit { get; set; } = new();
    public WrgRichtwerteDto Wrg { get; set; } = new();
    public LeitungsnetzVorgabenDto Leitungsnetz { get; set; } = new();

    /// <summary>
    /// Titel der BKP-Kapitel. null = nie angepasst, es gilt der Vorschlag des Programms; eine
    /// leere Liste = bewusst keine Titel (in der Ausschreibung steht dann nur die Nummer).
    /// </summary>
    public List<BkpTitelDto>? BkpTitel { get; set; }
}

/// <summary>
/// Eigene Vorgaben des Anwenders: Richtgeschwindigkeiten, Luftraten je Raumluft-Stufe,
/// Grenzwerte der Behaglichkeit, Richtwerte der Wärmerückgewinnung und Rechenwerte für
/// Formstücke und Leitungsnetz. Das Programm bringt
/// dafür keine Tabellen aus Regelwerken mit; der Anwender trägt seine Werte einmal ein,
/// danach gelten sie auf diesem Rechner in allen Projekten. Ablage im Benutzerprofil.
/// </summary>
public static class VorgabenStore
{
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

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
            return Path.Combine(dir, "vorgaben.json");
        }
    }

    /// <summary>Liest die Vorgaben; ohne Datei oder bei beschädigter Datei der Ausgangszustand.</summary>
    public static VorgabenDto Load()
    {
        try
        {
            var file = FilePath;
            if (!File.Exists(file)) return new();
            var dto = JsonSerializer.Deserialize<VorgabenDto>(File.ReadAllText(file), _json) ?? new();
            dto.Luftraten ??= new();
            dto.Behaglichkeit ??= new();
            dto.Wrg ??= new();
            dto.Leitungsnetz ??= new();
            return dto;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public static void Save(VorgabenDto vorgaben)
    {
        var file = FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        AtomicFile.WriteAllText(file, JsonSerializer.Serialize(vorgaben, _json));
    }
}
