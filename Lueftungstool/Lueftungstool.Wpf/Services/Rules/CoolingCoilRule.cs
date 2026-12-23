using Lueftungstool.Wpf.Models;
using System.Text;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and interlocks for the cooling coil
/// (Luftkühler / Kühlregister).
/// <para>Jede Eingabe des Sequenz-Editors des Luftkühlers steht im Kapitel.</para>
/// </summary>
public sealed class CoolingCoilRule : IControlRule
{
    public string Key => "CoolingCoilRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.KuehlregisterEnabled)
            return;

        var seq = concept.CoolerSequence;
        bool dx = (seq?.Medium ?? CoolerMedium.Wasser) == CoolerMedium.DX;

        // Die Sequenz folgt der Regelart des Apparats; ohne Sequenz gilt diese direkt.
        bool hasCascade = seq?.KaskadenregelungEnabled ?? concept.Functions.KaskadenregelungEnabled;

        // ── Text block ───────────────────────────────────────────────────────

        var controlDesc = hasCascade
            ? "Kaskadenregelung (Raumtemperatur als Führungsgrösse, Zulufttemperatur als Folgegrösse)"
            : "Zulufttemperaturregelung";

        var text = new StringBuilder();
        text.Append($"Das Kühlregister wird über eine {controlDesc} geregelt. ");
        text.Append(dx
            ? "Die Kälteleistung des Direktverdampfers wird durch den DDC-Regler stufenlos angefordert (0–10 V). "
            : "Das Kühlventil (Stellantrieb 0–10 V) wird durch den DDC-Regler angesteuert. ");
        // Der Sollwert der Sequenz (im Sequenz-Editor eingetragen) gilt; nur ohne Sequenz der Startwert
        text.Append($"Sollwert Zulufttemperatur Kühlfall: {seq?.SollwertZuluft_C ?? concept.Setpoints.SollZulufttemperaturKuehlen:F1} °C.");

        if (seq is not null)
        {
            text.Append(' ').Append(seq.FreeCoolingVorrangEnabled
                ? $"Freie Kühlung hat Vorrang: Unter {seq.UmschaltpunktAussen_C:F1} °C Aussentemperatur wird mit " +
                  "Aussenluft gekühlt, erst darüber ist das Kühlregister freigegeben."
                : $"Das Kühlregister ist ab {seq.UmschaltpunktAussen_C:F1} °C Aussentemperatur freigegeben.");

            text.Append($" Die Zulufttemperatur wird auf mindestens {seq.MinZulufttemperatur_C:F1} °C begrenzt.");

            if (!dx)
                text.Append($" Die Vorlauftemperatur des Kaltwassers beträgt mindestens {seq.VorlauftemperaturMin_C:F1} °C.");

            if (seq.TaupunktbegrenzungEnabled)
                text.Append($" Eine überlagerte Taupunktbegrenzung (Grenzwert {seq.TaupunktGrenzwert_C:F1} °C) nimmt die " +
                            "Kühlleistung zurück, damit an Kanälen und Auslässen kein Kondensat entsteht.");
        }

        ctx.AddTextBlock(
            sortOrder: 300,
            sectionKey: "Cooling",
            heading: "Luftkühler",
            content: text.ToString(),
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: dx ? "Kälteanforderung Sicherheitsstellung" : "Kühlventil Sicherheitsstellung",
            condition: "Anlage ausgeschaltet",
            action: dx ? "Kälteanforderung sperren (0 %)" : "Kühlventil schliessen (0 %)",
            severity: InterlockSeverity.Safety,
            sourceKey: Key);
    }
}
