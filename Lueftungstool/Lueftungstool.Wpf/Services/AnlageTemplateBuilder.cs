using System;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>
    /// Was in jeder Anlage steht, je Luftweg in Luftrichtung. Je Luftrichtung gibt es genau einen
    /// Ventilator: in der Zuluft gleich nach der Wärmerückgewinnung, in der Abluft zwischen Filter
    /// und Wärmerückgewinnung. Filter schützen die Wärmerückgewinnung auf beiden Eintrittsseiten,
    /// also in der Aussen- und in der Abluft; die Fortluft braucht keinen. Schalldämpfer sitzen am
    /// Ende der Zuluft und nach aussen, jeweils gleich bei der Öffnung ins Freie.
    /// </summary>
    public static IReadOnlyList<ApparatTyp> Grundkette(Medium medium) => medium switch
    {
        Medium.Aussenluft => [ApparatTyp.Wetterschutzgitter, ApparatTyp.Schalldaempfer, ApparatTyp.Filter],
        Medium.Zuluft     => [ApparatTyp.Ventilator, ApparatTyp.Schalldaempfer],
        Medium.Abluft     => [ApparatTyp.Filter, ApparatTyp.Ventilator],
        _                 => [ApparatTyp.Schalldaempfer, ApparatTyp.Regenhut],
    };

    /// <summary>
    /// Baut die Kette für die vorhandenen Luftwege. Bei «nur Zuluft» und «nur Abluft» entfällt der
    /// andere Luftweg und mit ihm, was beide verbindet: Wärmerückgewinnung und Umluft.
    /// </summary>
    public static AnlageTemplatePlan Build(
        AnlageTemplateOptions options, AnlagenArt anlagenArt = AnlagenArt.ZuUndAbluft)
    {
        bool zuluft = anlagenArt != AnlagenArt.NurAbluft;
        bool abluft = anlagenArt != AnlagenArt.NurZuluft;
        WrgTyp? wrg = zuluft && abluft ? options.Wrg : null;
        bool umluft = zuluft && abluft && options.Umluft;

        var devices = new List<DeviceSpec>();
        if (zuluft) ZuluftKette(devices, options, umluft);
        if (abluft) AbluftKette(devices, umluft);

        return new AnlageTemplatePlan
        {
            Devices = devices,
            WrgEnabled = wrg is not null,
            WrgTyp = wrg ?? WrgTyp.Plattentauscher,
            // Frostschutz nur sinnvoll, wenn es etwas zu schützen gibt.
            FrostschutzEnabled = options.Frostschutz && (wrg is not null || (zuluft && options.Heizen)),
        };
    }

    /// <summary>Zuluftweg in Luftrichtung: Aussenluft → Zuluft.</summary>
    private static void ZuluftKette(List<DeviceSpec> devices, AnlageTemplateOptions options, bool umluft)
    {
        devices.AddRange(Grund(Medium.Aussenluft));

        // Umluft: Die Umluftklappe sitzt direkt nach der Wärmerückgewinnung, vor Ventilator und
        // Registern – der Ventilator saugt die gemischte Luft an, Erhitzer und Kühler behandeln sie.
        if (umluft)
            devices.Add(Spec(Medium.Zuluft, ApparatTyp.Mischbox));

        foreach (var typ in Grundkette(Medium.Zuluft))
        {
            devices.Add(Spec(Medium.Zuluft, typ));
            if (typ != ApparatTyp.Ventilator)
                continue;

            // Der Ventilator drückt die Luft durch die Register.
            if (options.Heizen)
                devices.Add(Spec(Medium.Zuluft, ApparatTyp.Lufterhitzer));
            if (options.Kuehlen)
                devices.Add(Spec(Medium.Zuluft, ApparatTyp.Luftkuehler));
            if (options.Befeuchten)
                devices.Add(Spec(Medium.Zuluft, ApparatTyp.Befeuchter));
        }
    }

    /// <summary>Abluftweg in Luftrichtung: Abluft → Fortluft.</summary>
    private static void AbluftKette(List<DeviceSpec> devices, bool umluft)
    {
        devices.AddRange(Grund(Medium.Abluft));

        // Umluft: Der Abgriff ist der letzte Apparat der Abluft vor der Wärmerückgewinnung – im
        // Schema derselbe Platz wie die Umluftklappe in der Zuluft, nach Filter und Ventilator.
        if (umluft)
            devices.Add(Spec(Medium.Abluft, ApparatTyp.UmluftAbgriff));

        devices.AddRange(Grund(Medium.Fortluft));
    }

    private static IEnumerable<DeviceSpec> Grund(Medium medium)
        => Grundkette(medium).Select(typ => Spec(medium, typ));

    private static DeviceSpec Spec(Medium medium, ApparatTyp typ)
        => new(medium, typ, RegelTypDefaults.For(typ) ?? string.Empty);
}
