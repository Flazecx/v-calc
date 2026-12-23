using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Regeltechnik;
using System.Text;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and interlocks for the heating coil
/// (Lufterhitzer / Heizregister).
/// <para>Jede Eingabe des Sequenz-Editors des Lufterhitzers steht im Kapitel.</para>
/// </summary>
public sealed class HeatingCoilRule : IControlRule
{
    public string Key => "HeatingCoilRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.HeizregisterEnabled)
            return;

        var seq = concept.HeaterSequence;
        var medium = seq?.Medium ?? HeaterMedium.Wasser;

        // Die Sequenz folgt der Regelart des Apparats; ohne Sequenz gilt diese direkt.
        bool hasCascade = seq?.KaskadenregelungEnabled ?? concept.Functions.KaskadenregelungEnabled;

        // ── Text block ───────────────────────────────────────────────────────

        var controlDesc = hasCascade
            ? "Kaskadenregelung (Raumtemperatur als Führungsgrösse, Zulufttemperatur als Folgegrösse)"
            : "Zulufttemperaturregelung";

        var text = new StringBuilder();
        text.Append($"Das Heizregister wird über eine {controlDesc} geregelt. ");
        text.Append(medium switch
        {
            HeaterMedium.Elektrisch =>
                "Der Elektro-Lufterhitzer wird stufenlos über einen Leistungssteller durch den DDC-Regler angesteuert. ",
            HeaterMedium.Dampf =>
                "Das Dampfventil (Stellantrieb 0–10 V) wird durch den DDC-Regler angesteuert. ",
            _ =>
                "Das Heizventil (Stellantrieb 0–10 V) wird durch den DDC-Regler angesteuert. ",
        });
        // Der Sollwert der Sequenz (im Sequenz-Editor eingetragen) gilt; nur ohne Sequenz der Startwert
        text.Append($"Sollwert Zulufttemperatur Heizfall: {seq?.SollwertZuluft_C ?? concept.Setpoints.SollZulufttemperaturHeizen:F1} °C.");

        if (seq is not null)
        {
            text.Append(' ').Append(seq.FreigabeNachAussentemperatur
                ? $"Der Lufterhitzer ist freigegeben, solange die Aussentemperatur unter {seq.FreigabeGrenzwert_C:F1} °C liegt."
                : "Seine Freigabe hängt nicht von der Aussentemperatur ab.");

            if (medium == HeaterMedium.Wasser)
                text.Append($" Die Vorlauftemperatur des Heizwassers beträgt höchstens {seq.VorlauftemperaturMax_C:F1} °C.");
        }

        ctx.AddTextBlock(
            sortOrder: 200,
            sectionKey: "Heating",
            heading: "Lufterhitzer",
            content: text.ToString(),
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        if (medium == HeaterMedium.Elektrisch)
        {
            ctx.AddInterlock(
                description: "Elektro-Lufterhitzer Freigabe",
                condition: "Zuluftventilator nicht in Betrieb oder Übertemperatur am Register",
                action: "Elektro-Lufterhitzer sperren",
                severity: InterlockSeverity.Safety,
                sourceKey: Key);
            return;
        }

        var ventil = FrostschutzLogik.VentilName(medium);
        ctx.AddInterlock(
            description: $"{ventil} Frostschutzstellung",
            condition: "Anlage ausgeschaltet oder Frostschutz aktiv",
            action: $"{ventil} auf 100 % öffnen",
            severity: InterlockSeverity.Safety,
            sourceKey: Key);
    }
}
