using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Regeltechnik;
using System.Text;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and interlocks for the
/// heat-recovery unit (Wärmerückgewinnung, WRG).
/// <para>
/// Jede Eingabe des Sequenz-Editors der Wärmerückgewinnung steht im Kapitel. Der Schutz vor
/// Vereisung steht im Kapitel «Frostschutz» (<see cref="FrostProtectionRule"/>).
/// </para>
/// </summary>
public sealed class HeatRecoveryRule : IControlRule
{
    public string Key => "HeatRecoveryRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.WrgEnabled)
            return;

        var typ = concept.Functions.WrgTyp;
        var wrgTypName = typ switch
        {
            WrgTypConfig.Rotationswaermetauscher => "Rotationswärmetauscher",
            WrgTypConfig.Plattenwaermetauscher   => "Plattenwärmetauscher",
            WrgTypConfig.Kreislaufverbund        => "Kreislaufverbundsystem (KVS)",
            _                                    => "Wärmerückgewinnung"
        };

        var seq = concept.WrgSequence;

        // ── Text block ───────────────────────────────────────────────────────

        var text = new StringBuilder();
        text.Append($"Die Anlage ist mit einem {wrgTypName} ausgestattet. ");

        // Nur nennen, was es bei der Bauart gibt – die Angaben bleiben beim Wechsel der Bauart gespeichert.
        if (seq is { FeuchterueckgewinnungEnabled: true } && KannFeuchteZurueckgewinnen(typ))
            text.Append("Neben Wärme wird auch Feuchte aus der Abluft zurückgewonnen. ");
        if (seq is { SpuelzoneEnabled: true } && HatSpuelzone(typ))
            text.Append("Eine Spülzone verhindert, dass Abluft in die Zuluft verschleppt wird. ");

        text.Append("Die WRG wird automatisch gesteuert und optimiert die Energieeffizienz " +
                    "durch Rückgewinnung von Wärme aus der Abluft. " +
                    "Der Betrieb wird in Abhängigkeit der Aussen- und Zulufttemperatur geregelt.");

        if (seq is not null)
        {
            text.Append(' ').Append(seq.DrehzahlregelungEnabled
                ? $"Ihre Leistung wird stufenlos angepasst ({Stellmittel(typ, seq.BypassEnabled)})."
                : "Sie wird ein- und ausgeschaltet; ihre Leistung wird nicht stufenlos angepasst.");

            if (concept.Functions.HeizregisterEnabled)
                text.Append(' ').Append(seq.Prioritaet switch
                {
                    WrgPrioritaet.NachHeizregister =>
                        "In der Heizsequenz liegt sie nach dem Lufterhitzer: Sie wird erst zugeschaltet, " +
                        "wenn der Lufterhitzer voll ausgesteuert ist.",
                    WrgPrioritaet.Parallel =>
                        "In der Heizsequenz werden Wärmerückgewinnung und Lufterhitzer gleichzeitig ausgesteuert.",
                    _ =>
                        "In der Heizsequenz hat sie Vorrang: Der Lufterhitzer heizt erst nach, " +
                        "wenn die Wärmerückgewinnung voll ausgesteuert ist.",
                });

            text.Append(' ').Append(seq.FreigabeNachAussentemperatur
                ? $"Sie ist freigegeben, solange die Aussentemperatur unter {seq.FreigabeGrenzwert_C:F1} °C liegt."
                : "Ihre Freigabe hängt nicht von der Aussentemperatur ab.");

            if (seq.BypassEnabled && HatBypassklappe(typ))
                text.Append($" Über {seq.BypassUmschaltpunkt_C:F1} °C Aussentemperatur öffnet die Bypassklappe " +
                            "vollständig; die Aussenluft umgeht die Wärmerückgewinnung.");
        }

        ctx.AddTextBlock(
            sortOrder: 150,
            sectionKey: "HeatRecovery",
            heading: "Wärmerückgewinnung",
            content: text.ToString(),
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        if (!FrostschutzLogik.WrgVereisungsschutz(concept))
            return;

        ctx.AddInterlock(
            description: "Vereisungsschutz Wärmerückgewinnung",
            condition: FrostschutzLogik.WrgFolMin(concept) is double folMin
                ? $"Fortlufttemperatur nach der Wärmerückgewinnung unter {folMin:F1} °C"
                : "Frostgefahr auf der Fortluftseite der Wärmerückgewinnung",
            action: Schutzaktion(typ, seq?.BypassEnabled ?? true),
            severity: InterlockSeverity.Safety,
            sourceKey: Key);
    }

    /// <summary>
    /// Eine Bypassklappe gibt es am Plattenwärmetauscher. Der Rotor wird über seine Drehzahl
    /// verstellt, der Kreislaufverbund über sein Regelventil.
    /// </summary>
    internal static bool HatBypassklappe(WrgTypConfig typ)
        => typ is not (WrgTypConfig.Rotationswaermetauscher or WrgTypConfig.Kreislaufverbund);

    /// <summary>Eine Spülzone gibt es nur am Rotor.</summary>
    internal static bool HatSpuelzone(WrgTypConfig typ)
        => typ == WrgTypConfig.Rotationswaermetauscher;

    /// <summary>Im Kreislaufverbund sind die Luftströme getrennt: Feuchte geht nicht über.</summary>
    internal static bool KannFeuchteZurueckgewinnen(WrgTypConfig typ)
        => typ != WrgTypConfig.Kreislaufverbund;

    /// <summary>Womit die Leistung stufenlos verstellt wird – je nach Bauart.</summary>
    private static string Stellmittel(WrgTypConfig typ, bool mitBypass) => typ switch
    {
        WrgTypConfig.Rotationswaermetauscher => "Drehzahl des Rotors",
        WrgTypConfig.Kreislaufverbund        => "Regelventil des Kreislaufs",
        _ => mitBypass ? "Bypassklappe" : "Stellglied der Wärmerückgewinnung",
    };

    /// <summary>Was bei Vereisungsgefahr geschieht – je nach Bauart, als Stichwort für die Verriegelungsliste.</summary>
    internal static string Schutzaktion(WrgTypConfig typ, bool mitBypass) => typ switch
    {
        WrgTypConfig.Rotationswaermetauscher => "Drehzahl des Rotors zurücknehmen",
        WrgTypConfig.Kreislaufverbund        => "Regelventil des Kreislaufs zurücknehmen",
        _ => mitBypass ? "Bypassklappe öffnen" : "Leistung der Wärmerückgewinnung zurücknehmen",
    };
}
