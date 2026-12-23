using System;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>
/// Antriebsart eines Ventilators. Bewusst getrennt von <see cref="ApparatBauart"/>:
/// jene steuert das <b>Symbol</b>, diese steuert die <b>Elektrik</b> (ob im Schrank ein
/// Frequenzumrichter sitzt oder der Antrieb im Ventilator integriert ist).
/// Wird als Geräte-Parameter <c>antrieb</c> persistiert.
/// </summary>
public static class VentilatorAntrieb
{
    public const string ParamKey = "antrieb";

    /// <summary>Externer Frequenzumrichter im Schaltschrank.</summary>
    public const string Frequenzumrichter = "Frequenzumrichter (FU)";

    /// <summary>EC-Motor — Elektronik im Ventilator, Ansteuerung direkt 0–10 V.</summary>
    public const string EcMotor = "EC-Motor";

    public static readonly string[] Alle = { Frequenzumrichter, EcMotor };

    /// <summary>
    /// Vorgabe <b>FU</b>. Bestandsprojekte haben keinen <c>antrieb</c>-Parameter, und bis
    /// zur Einführung dieses Feldes erzeugte der Generator für jeden drehzahlgeregelten
    /// Ventilator einen FU-Ausgang. Der Default hält die I/O-Liste solcher Projekte stabil.
    /// </summary>
    public const string Default = Frequenzumrichter;

    /// <summary>True, wenn der Antrieb ein EC-Motor ist (kein Schrank-FU nötig).</summary>
    public static bool IstEcMotor(string? antrieb) =>
        string.Equals(antrieb?.Trim(), EcMotor, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Erwärmung der Luft durch den Ventilator. Der Ventilator gibt seine Antriebsleistung
/// als Wärme an den Luftstrom ab; den Druck dafür liefert der Druckverlust-Tab
/// (Gesamtdruck der Luftseite). Wird als Geräte-Parameter <c>fan_waerme</c> persistiert.
/// </summary>
public static class VentilatorWaerme
{
    public const string ParamKey = "fan_waerme";

    /// <summary>Die Erwärmung geht in den Luftzustand nach dem Ventilator ein.</summary>
    public const string Rechnen = "rechnen";

    /// <summary>Der Ventilator lässt den Luftzustand unverändert.</summary>
    public const string Vernachlaessigen = "vernachlässigen";

    public static readonly string[] Alle = { Rechnen, Vernachlaessigen };

    /// <summary>Vorgabe: rechnen. Gilt auch für Ventilatoren ohne den Parameter.</summary>
    public const string Default = Rechnen;

    /// <summary>True, solange die Erwärmung nicht ausdrücklich abgewählt ist.</summary>
    public static bool IstAktiv(string? wert) =>
        !string.Equals(wert?.Trim(), Vernachlaessigen, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Gesamtwirkungsgrad eines Ventilators: elektrische Leistung → Luftleistung, also
/// Ventilator × Motor × Antrieb. Eine Eingabe für zwei Rechnungen: die Erwärmung der Luft
/// durch den Ventilator und die energetische Bewertung (SFP-Wert, Ventilatorenergie).
/// Wird als Geräte-Parameter <c>eta</c> persistiert.
/// </summary>
public static class VentilatorWirkungsgrad
{
    public const string ParamKey = "eta";

    /// <summary>Beschriftung des Eingabefelds am Ventilator.</summary>
    public const string Label = "Gesamtwirkungsgrad η [%]";

    /// <summary>Herkunft in der Energiebewertung, wenn die Luftseite einen Ventilator hat.</summary>
    public const string HerkunftSchema = "Ventilator im Schema";

    /// <summary>Herkunft, solange im Schema für die Luftseite kein Ventilator steht.</summary>
    public const string HerkunftStartwert = "Startwert, kein Ventilator im Schema";

    /// <summary>Startwert in %: ein runder, frei gewählter Anhaltswert, kein Kennwert eines Geräts.</summary>
    public const double DefaultPercent = Lueftungstool.Core.Psychrometrics.DeviceEngine.DefaultFanEta_Percent;
}

/// <summary>
/// Auslösequelle einer motorischen Brandschutzklappe: kommt der Schliessbefehl zentral
/// von der Brandmeldeanlage über die DDC, oder sitzt ein Rauchmelder direkt an der Klappe?
/// Wird als Geräte-Parameter <c>bsk_ausloesung</c> persistiert.
/// </summary>
/// <remarks>
/// Nur relevant bei <c>RegelTyp == "Motorisch (Federrücklauf)"</c>; eine Schmelzlot-Klappe
/// hat gar keine Auslöseelektrik.
/// </remarks>
public static class BskAusloesung
{
    public const string ParamKey = "bsk_ausloesung";

    /// <summary>Schliessbefehl zentral von der Brandmeldeanlage über die DDC.</summary>
    public const string ZentralBma = "Zentral (BMA über DDC)";

    /// <summary>Rauchmelder direkt an der Klappe, löst lokal aus.</summary>
    public const string LokalRauchmelder = "Lokal (Rauchmelder an Klappe)";

    public static readonly string[] Alle = { ZentralBma, LokalRauchmelder };

    /// <summary>Vorgabe zentral — das war das bisher einzige abgebildete Verhalten.</summary>
    public const string Default = ZentralBma;

    /// <summary>True, wenn ein Rauchmelder direkt an der Klappe sitzt.</summary>
    public static bool IstLokalerRauchmelder(string? ausloesung) =>
        string.Equals(ausloesung?.Trim(), LokalRauchmelder, StringComparison.OrdinalIgnoreCase);
}
