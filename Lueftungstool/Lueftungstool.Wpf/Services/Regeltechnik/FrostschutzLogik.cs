using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Regeltechnik;

/// <summary>
/// Frostschutz der wasserführenden Register, so wie er gilt: Grenzwert und Schutzaktion der
/// Sequenz, die ihn führt.
/// </summary>
/// <param name="Grenzwert_C">Auslösetemperatur [°C]; <c>null</c>, wenn das Konzept keine Sequenz hat.</param>
/// <param name="Strategie">Schutzaktion.</param>
/// <param name="Verzoegerung_s">Auslöseverzögerung [s] aus der Sicherheitssequenz; <c>null</c>, wenn dort kein Frostschutz eingeschaltet ist.</param>
/// <param name="AmLufterhitzer">Der Schutz gilt (auch) einem Lufterhitzer mit Wasser oder Dampf – dann öffnet sein Ventil.</param>
public sealed record RegisterFrostschutz(
    double? Grenzwert_C,
    FrostrategieTyp Strategie,
    int? Verzoegerung_s,
    bool AmLufterhitzer);

/// <summary>
/// Eine einzige Stelle, die entscheidet, ob und wie die Anlage vor Frost geschützt wird.
/// Kapiteltext und Regelkreis fragen beide hier – so nennen sie dasselbe.
/// <para>
/// Zwei verschiedene Dinge: Der <b>Frostschutz der Register</b> schützt Wasser oder Dampf im
/// Lufterhitzer und Wasser im Luftkühler vor dem Einfrieren (Thermostat am Register). Der
/// <b>Vereisungsschutz der Wärmerückgewinnung</b> hält die Fortluft nach dem Übertrager über
/// einer Grenze, damit Kondensat nicht gefriert; seine Grenze ist «FOL min» der Auslegung.
/// </para>
/// </summary>
public static class FrostschutzLogik
{
    /// <summary>Der Lufterhitzer führt Wasser oder Dampf (ein Elektro-Lufterhitzer kann nicht einfrieren).</summary>
    public static bool ErhitzerKannEinfrieren(ControlConceptDefinition cc, bool hatErhitzer)
        => hatErhitzer && (cc.HeaterSequence?.Medium ?? HeaterMedium.Wasser) != HeaterMedium.Elektrisch;

    /// <summary>Wie das Ventil des Lufterhitzers im Text heisst.</summary>
    public static string VentilName(HeaterMedium medium)
        => medium == HeaterMedium.Dampf ? "Dampfventil" : "Heizventil";

    /// <summary>Der Luftkühler führt Wasser (ein Direktverdampfer nicht).</summary>
    public static bool KuehlerKannEinfrieren(ControlConceptDefinition cc, bool hatKuehler)
        => hatKuehler && (cc.CoolerSequence?.Medium ?? CoolerMedium.Wasser) != CoolerMedium.DX;

    /// <summary>
    /// Frostschutz der Register, oder <c>null</c>, wenn es keinen gibt: Frostschutz der Anlage
    /// ausgeschaltet, kein wasserführendes Register, oder in den Sequenz-Editoren abgewählt.
    /// Es führt der Lufterhitzer, wenn sein Frostschutz eingeschaltet ist, sonst die
    /// Sicherheitssequenz. Ein Konzept ganz ohne Sequenzen nennt nur die Schutzaktion.
    /// </summary>
    public static RegisterFrostschutz? Register(ControlConceptDefinition cc, bool hatErhitzer, bool hatKuehler)
    {
        if (!cc.Safety.FrostschutzEnabled)
            return null;

        bool erhitzer = ErhitzerKannEinfrieren(cc, hatErhitzer);
        bool kuehler = KuehlerKannEinfrieren(cc, hatKuehler);
        if (!erhitzer && !kuehler)
            return null;

        int? verzoegerung = cc.SafetySequence is { FrostschutzEnabled: true } s0 ? s0.FrostVerzoegerung_s : null;

        if (erhitzer && cc.HeaterSequence is { FrostschutzEnabled: true } h)
            return new RegisterFrostschutz(h.FrostGrenzwert_C, h.Froststrategie, verzoegerung, AmLufterhitzer: true);

        if (cc.SafetySequence is { FrostschutzEnabled: true } s)
            return new RegisterFrostschutz(s.FrostGrenzwert_C, s.Froststrategie, verzoegerung, erhitzer);

        if (cc.HeaterSequence is null && cc.SafetySequence is null)
            return new RegisterFrostschutz(null, cc.Safety.Froststrategie, null, erhitzer);

        return null;
    }

    /// <summary>Die Wärmerückgewinnung wird vor Vereisung geschützt (Frostschutz der Anlage eingeschaltet).</summary>
    public static bool WrgVereisungsschutz(ControlConceptDefinition cc)
        => cc.Functions.WrgEnabled && cc.Safety.FrostschutzEnabled;

    /// <summary>
    /// Frostgrenze der Wärmerückgewinnung [°C]: «FOL min» der Auslegung, dort wo die Auslegung
    /// den Wert anwendet; sonst <c>null</c>.
    /// </summary>
    public static double? WrgFolMin(ControlConceptDefinition cc)
        => WrgVereisungsschutz(cc) ? cc.Safety.WrgFolMin_C : null;
}
