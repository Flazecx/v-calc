using System;
using System.Collections.Generic;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services;

/// <summary>Ein einzelner Apparat der generierten Vorlagenkette.</summary>
public readonly record struct DeviceSpec(Medium Medium, ApparatTyp Typ, string RegelTyp);

/// <summary>
/// Ergebnis von <see cref="AnlageTemplateBuilder.Build"/>: die Apparatekette plus WRG-/Frost-
/// Einstellungen, die das ViewModel anwendet. Die Apparate eines Luftwegs stehen in Luftrichtung;
/// wie herum der Luftweg im Schema gezeichnet wird, entscheidet erst das ViewModel.
/// </summary>
public sealed class AnlageTemplatePlan
{
    public IReadOnlyList<DeviceSpec> Devices { get; init; } = Array.Empty<DeviceSpec>();
    public bool WrgEnabled { get; init; }
    public WrgTyp WrgTyp { get; init; }
    public bool FrostschutzEnabled { get; init; }
}

/// <summary>
/// Übersetzt <see cref="AnlageTemplateOptions"/> deterministisch in eine fertige
/// Apparatekette. Reine Funktion ohne WPF-Abhängigkeit (testbar). Die
/// Regelungsarten stammen aus <see cref="RegelTypDefaults"/>, damit der Apparat
/// sofort I/O-Punkte erzeugt — identisch zum interaktiven Add-Pfad.
/// </summary>
public static class AnlageTemplateBuilder
{
    public static AnlageTemplatePlan Build(AnlageTemplateOptions options)
    {
        var devices = new List<DeviceSpec>();

        // ── Zuluftpfad: Aussenluft → Zuluft ──────────────────────────────────
        devices.Add(Spec(Medium.Aussenluft, ApparatTyp.Wetterschutzgitter));
        devices.Add(Spec(Medium.Aussenluft, ApparatTyp.Filter));

        // Umluft: Die Umluftklappe sitzt direkt nach der Wärmerückgewinnung, vor den Registern –
        // Erhitzer und Kühler behandeln die gemischte Luft.
        if (options.Umluft)
            devices.Add(Spec(Medium.Zuluft, ApparatTyp.Mischbox));

        if (options.Heizen)
            devices.Add(Spec(Medium.Zuluft, ApparatTyp.Lufterhitzer));
        if (options.Kuehlen)
            devices.Add(Spec(Medium.Zuluft, ApparatTyp.Luftkuehler));
        if (options.Befeuchten)
            devices.Add(Spec(Medium.Zuluft, ApparatTyp.Befeuchter));

        // Der Schalldämpfer sitzt zwischen Ventilator und Räumen – nur dort dämpft er, was der
        // Ventilator in die Zuluft abstrahlt.
        devices.Add(Spec(Medium.Zuluft, ApparatTyp.Ventilator));
        devices.Add(Spec(Medium.Zuluft, ApparatTyp.Schalldaempfer));

        // ── Abluftpfad: Abluft → Fortluft ────────────────────────────────────
        // In Luftrichtung: Der Filter steht vor dem Ventilator.
        devices.Add(Spec(Medium.Abluft, ApparatTyp.Filter));
        devices.Add(Spec(Medium.Abluft, ApparatTyp.Ventilator));

        // Umluft: Der Abgriff ist der letzte Apparat der Abluft vor der Wärmerückgewinnung – im
        // Schema derselbe Platz wie die Umluftklappe in der Zuluft, nach Filter und Ventilator.
        if (options.Umluft)
            devices.Add(Spec(Medium.Abluft, ApparatTyp.UmluftAbgriff));

        devices.Add(Spec(Medium.Fortluft, ApparatTyp.Wetterschutzgitter));

        var wrgEnabled = options.Wrg is not null;

        return new AnlageTemplatePlan
        {
            Devices = devices,
            WrgEnabled = wrgEnabled,
            WrgTyp = options.Wrg ?? WrgTyp.Plattentauscher,
            // Frostschutz nur sinnvoll, wenn es etwas zu schützen gibt.
            FrostschutzEnabled = options.Frostschutz && (wrgEnabled || options.Heizen),
        };
    }

    private static DeviceSpec Spec(Medium medium, ApparatTyp typ)
        => new(medium, typ, RegelTypDefaults.For(typ) ?? string.Empty);
}
