namespace Lueftungstool.Wpf.Models;

public enum MsrlEmpfehlungTyp
{
    Hinweis,
    Warnung,
}

/// <summary>
/// Quick-Fix-Aktion, die eine MSRL-Empfehlung direkt behebt.
/// Die Zuordnung Aktion → Zustandsänderung macht <c>SchemaViewModel.ApplyMsrlFix</c>;
/// der Service bleibt dadurch WPF-frei.
/// </summary>
public enum MsrlFixAction
{
    None,
    FrostschutzAktivieren,
    WrgSteuerungAktivieren,
    VavAktivieren,
    BrandfallAktivieren,
    BetriebsartBetriebsprogramm,
    StandardRegelTypenZuweisen,
}

public class MsrlEmpfehlung
{
    public MsrlEmpfehlungTyp Typ { get; }
    public string Titel { get; }
    public string Beschreibung { get; }

    /// <summary>Quick-Fix, der die Empfehlung direkt umsetzt. None = nur informativ.</summary>
    public MsrlFixAction FixAction { get; }

    /// <summary>Button-Beschriftung des Quick-Fix (null, wenn keiner existiert).</summary>
    public string? FixLabel { get; }

    public bool HasFix => FixAction != MsrlFixAction.None;

    public MsrlEmpfehlung(
        MsrlEmpfehlungTyp typ, string titel, string beschreibung,
        MsrlFixAction fixAction = MsrlFixAction.None, string? fixLabel = null)
    {
        Typ = typ;
        Titel = titel;
        Beschreibung = beschreibung;
        FixAction = fixAction;
        FixLabel = fixAction == MsrlFixAction.None ? null : fixLabel;
    }
}
