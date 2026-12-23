using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and safety interlocks for the
/// fire/smoke evacuation function (Brandfall).
/// <para>
/// Was im Brandfall geschieht, steht im Sequenz-Editor «Sicherheit»: Ventilatoren stoppen,
/// Brandschutzklappen schliessen, Verzögerung. Ohne Sequenz gilt: beides, sofort.
/// </para>
/// </summary>
public sealed class BrandfallRule : IControlRule
{
    public string Key => "BrandfallRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Safety.BrandfallEnabled)
            return;

        var seq = concept.SafetySequence;
        bool stop = seq?.BrandfallVentilatorenStop ?? true;
        bool klappen = seq?.BrandfallKlappenSchliessen ?? true;
        int verzoegerung = seq?.BrandfallVerzoegerung_s ?? 0;
        var wann = verzoegerung > 0 ? $"nach {verzoegerung} s" : "sofort";

        // ── Text block ───────────────────────────────────────────────────────

        var folge = (stop, klappen) switch
        {
            (true, true) =>
                $"werden {wann} alle Ventilatoren gestoppt und die Brandschutzklappen (BSK) geschlossen. " +
                "Die Rückmeldeposition der Klappen wird überwacht. ",
            (true, false) =>
                $"werden {wann} alle Ventilatoren gestoppt. ",
            (false, true) =>
                $"werden {wann} die Brandschutzklappen (BSK) geschlossen; die Ventilatoren werden nicht gestoppt. " +
                "Die Rückmeldeposition der Klappen wird überwacht. ",
            _ =>
                "wird ein Alarm ausgegeben; Ventilatoren und Brandschutzklappen bleiben unverändert. ",
        };

        ctx.AddTextBlock(
            sortOrder: 600,
            sectionKey: "Safety.Fire",
            heading: "Brandfallsteuerung",
            content: "Bei Aktivierung des Brandfallsignals der Brandmeldeanlage (potentialfreier Kontakt) " +
                     folge +
                     "Ein Wiederanlauf der Anlage ist nur nach Quittierung durch den Betreiber möglich.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        var aktion = (stop, klappen) switch
        {
            (true, true)  => "Alle Ventilatoren stoppen, BSK schliessen, Alarm ausgeben",
            (true, false) => "Alle Ventilatoren stoppen, Alarm ausgeben",
            (false, true) => "BSK schliessen, Alarm ausgeben",
            _             => "Alarm ausgeben",
        };

        ctx.AddInterlock(
            description: verzoegerung > 0 ? "Brandfall-Abschaltung" : "Brandfall-Sofortabschaltung",
            condition: verzoegerung > 0
                ? $"Brandfallsignal der Brandmeldeanlage aktiv (Verzögerung {verzoegerung} s)"
                : "Brandfallsignal der Brandmeldeanlage aktiv",
            action: aktion,
            severity: InterlockSeverity.Safety,
            sourceKey: Key);

        if (klappen)
            ctx.AddInterlock(
                description: "Brandfall-Klappenüberwachung",
                condition: "Rückmeldung BSK nicht vollständig geschlossen",
                action: "Alarm ausgeben",
                severity: InterlockSeverity.Alarm,
                sourceKey: Key);
    }
}
