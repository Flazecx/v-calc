using Lueftungstool.Wpf.Services.Schema;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Leitet aus den Regeltechnik-Einstellungen eine strukturierte I/O-Liste ab.
/// </summary>
public static class IoListGenerator
{
    /// <summary>Delegate used by the private Add* methods to register an IO entry.</summary>
    private delegate IoEntry AddFunc(
        string tag, string bezeichnung, IoRichtung richtung,
        IoSignalTyp signal, IoKategorie kategorie, string apparat,
        string bemerkung = "", SensorSubtype? subtype = null,
        string? sourceDescription = null, IoPointType? typeHint = null);

    /// <summary>
    /// Ein Apparat als Eingabe für die I/O-Ableitung. Bewusst ein Record statt eines Tupels:
    /// betriebsmittelspezifische Angaben (Antriebsart, Auslösequelle) kommen additiv dazu,
    /// ohne bestehende Aufrufer zu brechen.
    /// </summary>
    /// <param name="Antrieb">Ventilator-Antriebsart (<see cref="Services.Schema.VentilatorAntrieb"/>); <c>null</c> = Vorgabe FU.</param>
    /// <param name="Ausloesung">BSK-Auslösequelle (<see cref="Services.Schema.BskAusloesung"/>); <c>null</c> = Vorgabe zentral.</param>
    public sealed record IoDeviceRow(
        string DisplayName,
        int DeviceId,
        ApparatTyp Typ,
        string RegelTyp,
        string? Antrieb = null,
        string? Ausloesung = null);

    /// <summary>
    /// Kompatibilitäts-Überladung ohne Betriebsmittel-Angaben: Antriebsart und Auslösequelle
    /// laufen auf ihre Vorgaben (FU bzw. zentral), was dem Verhalten vor deren Einführung entspricht.
    /// </summary>
    public static List<IoEntry> Generate(
        IEnumerable<(string DisplayName, int DeviceId, ApparatTyp Typ, string RegelTyp)> rows,
        bool hasFrostschutz,
        bool hasBrandfall,
        bool hasFreigabeNachlauf,
        bool hasCo2Steuerung,
        bool hasAnwesenheit,
        bool hasWrgSteuerung = false,
        WrgTyp? wrgTyp = null,
        bool hasFortluftBegrenzung = false)
        => Generate(
            rows.Select(r => new IoDeviceRow(r.DisplayName, r.DeviceId, r.Typ, r.RegelTyp)),
            hasFrostschutz, hasBrandfall, hasFreigabeNachlauf,
            hasCo2Steuerung, hasAnwesenheit, hasWrgSteuerung, wrgTyp, hasFortluftBegrenzung);

    /// <summary>Kennung des Fortluft-Temperaturfühlers der Wärmerückgewinnung (Messgrösse zu «FOL min»).</summary>
    public const string FortluftfuehlerWrg = "B-WRG-TE";

    public static List<IoEntry> Generate(
        IEnumerable<IoDeviceRow> rows,
        bool hasFrostschutz,
        bool hasBrandfall,
        bool hasFreigabeNachlauf,
        bool hasCo2Steuerung,
        bool hasAnwesenheit,
        bool hasWrgSteuerung = false,
        WrgTyp? wrgTyp = null,
        bool hasFortluftBegrenzung = false,
        bool hatWasserErhitzer = true)
    {
        var entries = new List<IoEntry>();
        int nr = 1;
        int? currentDeviceId = null;

        // Jeder Apparat stellt seinen Datenpunkten ein Kürzel voran. Es ist auf zehn Zeichen
        // begrenzt, und dabei fallen «Lufterhitzer (ZUL12)» und «Luftkühler (ZUL13)» zusammen.
        // Der spätere Apparat trägt dann sein ungekürztes Kürzel – sonst hätten zwei Datenpunkte
        // dieselbe Kennung. Wer sein Kürzel schon hat, behält es.
        var vergebeneKuerzel = new HashSet<string>(StringComparer.Ordinal);
        string? laufenderName = null;   // Apparat, dessen Punkte gerade entstehen
        string? gekuerzt = null;        // sein Kürzel, wie es die Bausteine unten bilden
        string? eigenesKuerzel = null;  // was er tatsächlich trägt; steht beim ersten Punkt fest

        IoEntry Add(string tag, string bezeichnung, IoRichtung richtung,
            IoSignalTyp signal, IoKategorie kategorie, string apparat,
            string bemerkung = "", SensorSubtype? subtype = null,
            string? sourceDescription = null, IoPointType? typeHint = null)
        {
            if (gekuerzt != null && laufenderName != null
                && tag.StartsWith(gekuerzt + "-", StringComparison.Ordinal))
            {
                eigenesKuerzel ??= EindeutigesKuerzel(gekuerzt, laufenderName, vergebeneKuerzel);
                if (!string.Equals(eigenesKuerzel, gekuerzt, StringComparison.Ordinal))
                    tag = eigenesKuerzel + tag[gekuerzt.Length..];
            }

            var e = new IoEntry
            {
                Nr = nr++,
                Tag = tag,
                Bezeichnung = bezeichnung,
                Richtung = richtung,
                Signal = signal,
                Kategorie = kategorie,
                Apparat = apparat,
                Bemerkung = bemerkung,
                SourceDeviceId = currentDeviceId,
                Subtype = subtype,
                SourceDescription = sourceDescription,
                IoPointTypeHint = typeHint,
            };
            entries.Add(e);
            return e;
        }

        foreach (var row in rows)
        {
            var (displayName, deviceId, typ, regelTyp) = (row.DisplayName, row.DeviceId, row.Typ, row.RegelTyp);
            currentDeviceId = deviceId;
            laufenderName = displayName;
            gekuerzt = ShortenName(displayName);
            eigenesKuerzel = null;

            // Filter: Feld-Differenzdruckwächter IMMER (unabhängig von einer Regelungsart).
            if (typ == ApparatTyp.Filter)
            {
                AddFilterIo(displayName, Add);
                continue;
            }

            if (string.IsNullOrWhiteSpace(regelTyp))
                continue;

            switch (typ)
            {
                case ApparatTyp.Ventilator:
                    AddVentilatorIo(displayName, regelTyp, row.Antrieb, Add);
                    break;
                case ApparatTyp.Einstellklappe:
                case ApparatTyp.Jalousieklappe:
                case ApparatTyp.GliederklappeGleichlauf:
                case ApparatTyp.GliederklappeGegenlauf:
                    AddKlappeIo(displayName, regelTyp, Add);
                    break;
                case ApparatTyp.Brandschutzklappe:
                    AddBrandschutzklappeIo(displayName, regelTyp, row.Ausloesung, Add);
                    break;
                case ApparatTyp.Mischbox:
                    AddMischboxIo(displayName, regelTyp, Add);
                    break;
                case ApparatTyp.Lufterhitzer:
                    AddLufterhitzerIo(displayName, regelTyp, Add);
                    break;
                case ApparatTyp.Luftkuehler:
                    AddLuftkuehlerIo(displayName, regelTyp, Add);
                    break;
                case ApparatTyp.Befeuchter:
                    AddBefeuchterIo(displayName, regelTyp, Add);
                    break;
            }
        }

        // System-level entries (no device parent)
        currentDeviceId = null;

        if (hasWrgSteuerung && wrgTyp is not null)
            AddWrgIo(wrgTyp.Value, hasFortluftBegrenzung, Add);
        if (hasFrostschutz)
            AddFrostschutzIo(Add, hatWasserErhitzer);
        if (hasBrandfall)
            AddBrandfallIo(Add);
        if (hasFreigabeNachlauf)
            AddFreigabeNachlaufIo(Add);
        if (hasCo2Steuerung)
            Add("B-CO2", "CO₂-Sensor", IoRichtung.Eingang, IoSignalTyp.Analog,
                IoKategorie.Sensor, "—", "CO₂-Grenzwert-Überwachung", SensorSubtype.CO2,
                "CO₂-Steuerung (global)");
        if (hasAnwesenheit)
            Add("B-PRES", "Präsenzmelder", IoRichtung.Eingang, IoSignalTyp.Digital,
                IoKategorie.Sensor, "—", "Anwesenheitserkennung",
                sourceDescription: "Anwesenheitserkennung (global)", typeHint: IoPointType.PresenceDetector);

        return entries;
    }

    /// <summary>
    /// Führt doppelte MESS-Fühler (Temperatur/Feuchte) zusammen, die im GLEICHEN Medium dieselbe
    /// Grösse an derselben Stelle messen (gleiche Bezeichnung). Beispiel: den Zulufttemperaturfühler,
    /// den sowohl Lufterhitzer als auch Luftkühler erzeugen, gibt es danach nur EINMAL (gemeinsamer
    /// Fühler). Aussen-/Raumfühler bleiben getrennt (andere Bezeichnung), Medien werden nicht
    /// vermischt, und gerätespezifische Sensoren (Stau-/Differenzdruck, Betriebs-/Störmeldungen
    /// ohne Mess-Subtype) bleiben unberührt. Behält jeweils das erste Vorkommen und nummeriert
    /// die Liste anschliessend lückenlos neu.
    /// </summary>
    public static List<IoEntry> MergeDuplicateMeasurementSensors(
        IReadOnlyList<IoEntry> entries,
        Func<int?, Medium?> mediumLookup)
    {
        var result = new List<IoEntry>(entries.Count);
        var seen = new HashSet<(Medium?, SensorSubtype, string)>();

        foreach (var e in entries)
        {
            if (IsShareableMeasurementSensor(e))
            {
                var key = (mediumLookup(e.SourceDeviceId), e.Subtype!.Value, e.Bezeichnung ?? "");
                if (!seen.Add(key))
                    continue; // Duplikat → überspringen (gemeinsamer Fühler)
            }
            result.Add(e);
        }

        for (int i = 0; i < result.Count; i++)
            result[i].Nr = i + 1;

        return result;
    }

    /// <summary>
    /// Nur Luftzustands-Messfühler (Temperatur/Feuchte) eines Apparats sind zwischen Apparaten
    /// teilbar — sie messen eine einzige Grösse im Luftstrom. Betriebs-/Störmeldungen (kein Subtype)
    /// und gerätespezifische Druckfühler (Stau-/Differenzdruck der Ventilatorregelung) bleiben
    /// eigenständig.
    /// </summary>
    private static bool IsShareableMeasurementSensor(IoEntry e) =>
        e.Kategorie == IoKategorie.Sensor
        && e.SourceDeviceId.HasValue
        && e.Subtype is SensorSubtype.Temperature or SensorSubtype.Humidity;

    // ── Ventilator ─────────────────────────────────────────────────────────

    private static void AddVentilatorIo(string name, string regelTyp, string? antrieb, AddFunc add)
    {
        var prefix = ShortenName(name);
        var src = $"{name} / {regelTyp}";

        // Feld am Apparat: Differenzdruckwächter (Strömungs-/Betriebsüberwachung) + Revisionsschalter.
        add($"{prefix}-PD", "Differenzdruckwächter Ventilator", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, name, "Strömungs-/Betriebsüberwachung",
            subtype: SensorSubtype.DifferentialPressure, sourceDescription: $"{src} — Feld (am Ventilator)", typeHint: IoPointType.DifferentialPressureSwitch);
        add($"{prefix}-REV", "Revisionsschalter Ventilator", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, name, "Reparatur-/Revisionsschalter",
            sourceDescription: $"{src} — Feld (am Ventilator)", typeHint: IoPointType.RepairSwitch);

        // Allgemeine DDC-Funktionen → Schaltschrank (nicht am Apparat).
        add($"{prefix}-XQ", "Betriebsmeldung Ventilator", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Betriebsart, name, "Rückmeldung Lauf",
            sourceDescription: $"{src} — Schaltschrank", typeHint: IoPointType.OperatingIndicator);
        add($"{prefix}-SF", "Störmeldung Ventilator", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Stoerung, name, "Motorschutzrelais",
            sourceDescription: $"{src} — Schaltschrank");
        add($"{prefix}-YQ", "Freigabe Ventilator", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Freigabe, name, "Start/Stop",
            sourceDescription: $"{src} — Schaltschrank");

        // Drehzahlstellsignal — aber je nach Antriebsart an einem anderen Ort:
        // FU  → Umrichter sitzt im Schaltschrank.
        // EC  → Elektronik ist im Ventilator integriert; es gibt keinen Schrank-FU,
        //       nur das 0–10-V-Sollwertsignal ins Feld. Vor der Einführung der
        //       Antriebsart bekam auch ein EC-Ventilator einen FU ausgewiesen.
        if (regelTyp is "Druckregelung Staudruck" or "Druckregelung Düsenmessung"
            or "Druckregelung Aussendruckfühler" or "Drehzahlregelung")
        {
            if (VentilatorAntrieb.IstEcMotor(antrieb))
            {
                add($"{prefix}-YD", "Drehzahlsollwert EC-Motor", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, name, "0–10 V, Antrieb im Ventilator integriert",
                    sourceDescription: $"{src} — Feld (EC-Motor am Ventilator)", typeHint: IoPointType.EcDriveSetpoint);
            }
            else
            {
                add($"{prefix}-YF", "Frequenzumrichter", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, name, "0–10 V / 4–20 mA",
                    sourceDescription: $"{src} — Schaltschrank (Drehzahl-/Druckregelung)", typeHint: IoPointType.FrequencyConverter);
            }
        }

        // Druckregelung braucht die Messgrösse: variantenspezifischer Analog-Fühler.
        switch (regelTyp)
        {
            case "Druckregelung Staudruck":
                add($"{prefix}-PE", "Kanaldruckfühler (Staudruck)", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Regelgrösse Druckregelung",
                    subtype: SensorSubtype.Pressure, sourceDescription: $"{src} — Feld (Kanal)");
                break;
            case "Druckregelung Düsenmessung":
                add($"{prefix}-FE", "Volumenstrommessung (Einlaufdüse)", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Regelgrösse Druckregelung",
                    subtype: SensorSubtype.Airflow, sourceDescription: $"{src} — Feld (Ventilator-Einlaufdüse)");
                break;
            case "Druckregelung Aussendruckfühler":
                add($"{prefix}-PE", "Referenzdruckfühler aussen", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Regelgrösse Druckregelung",
                    subtype: SensorSubtype.Pressure, sourceDescription: $"{src} — Feld (Referenz aussen)");
                break;
        }
    }

    // ── Klappen (Antriebsart: stetig / auf-zu / antriebslos) ───────────────

    private static void AddKlappeIo(string name, string regelTyp, AddFunc add)
    {
        var prefix = ShortenName(name);
        var src = $"{name} / {regelTyp}";

        switch (regelTyp)
        {
            case "Stetig (0–10 V)":
                add($"{prefix}-YK", "Klappenantrieb stetig", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, name, "0–10 V",
                    sourceDescription: $"{src} — Feld (an der Klappe)", typeHint: IoPointType.DamperActuator);
                break;

            case "Auf/Zu":
                add($"{prefix}-YK", "Klappenantrieb Auf/Zu", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Aktor, name, "Zweipunkt-Antrieb",
                    sourceDescription: $"{src} — Feld (an der Klappe)", typeHint: IoPointType.DamperActuator);
                add($"{prefix}-GS", "Endschalter Klappe AUF", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, name, "Rückmeldung",
                    sourceDescription: $"{src} — Feld (an der Klappe)", typeHint: IoPointType.EndSwitch);
                break;

            // "Antriebslos": bewusst keine IO-Punkte (manuelle Klappe).
        }
    }

    /// <summary>
    /// Mischbox (Umluft): je ein Antrieb für die Aussenluft- und die Umluftklappe
    /// (gegenläufig gekoppelt) — die Zuluftmenge ergibt sich aus der Mischung.
    /// </summary>
    private static void AddMischboxIo(string name, string regelTyp, AddFunc add)
    {
        var prefix = ShortenName(name);
        var src = $"{name} / {regelTyp}";

        switch (regelTyp)
        {
            case "Stetig (0–10 V)":
                add($"{prefix}-YAU", "Klappenantrieb Aussenluft", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, name, "0–10 V, gegenläufig zur Umluftklappe",
                    sourceDescription: $"{src} — Feld (Aussenluftklappe)", typeHint: IoPointType.DamperActuator);
                add($"{prefix}-YUM", "Klappenantrieb Umluft", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, name, "0–10 V, gegenläufig zur Aussenluftklappe — Zuluft resultierend",
                    sourceDescription: $"{src} — Feld (Umluftklappe)", typeHint: IoPointType.DamperActuator);
                break;

            case "Auf/Zu":
                add($"{prefix}-YAU", "Klappenantrieb Aussenluft Auf/Zu", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Aktor, name, "Zweipunkt, gegenläufig zur Umluftklappe",
                    sourceDescription: $"{src} — Feld (Aussenluftklappe)", typeHint: IoPointType.DamperActuator);
                add($"{prefix}-YUM", "Klappenantrieb Umluft Auf/Zu", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Aktor, name, "Zweipunkt, gegenläufig zur Aussenluftklappe",
                    sourceDescription: $"{src} — Feld (Umluftklappe)", typeHint: IoPointType.DamperActuator);
                break;

            // "Antriebslos": bewusst keine IO-Punkte.
        }
    }

    private static void AddBrandschutzklappeIo(string name, string regelTyp, string? ausloesung, AddFunc add)
    {
        // "Antriebslos (Schmelzlot)": keine IO-Punkte.
        if (regelTyp != "Motorisch (Federrücklauf)") return;

        var prefix = ShortenName(name);
        bool lokal = BskAusloesung.IstLokalerRauchmelder(ausloesung);
        var quelle = lokal ? BskAusloesung.LokalRauchmelder : BskAusloesung.ZentralBma;
        var src = $"{name} / {regelTyp} / {quelle}";

        add($"{prefix}-YK", "Ansteuerung Brandschutzklappe", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Aktor, name,
            lokal ? "Federrücklauf-Antrieb, Auslösung lokal" : "Federrücklauf-Antrieb",
            sourceDescription: $"{src} — Feld (an der Klappe)", typeHint: IoPointType.DamperActuator);
        add($"{prefix}-GA", "Endlage AUF", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, name, "Endlagenmeldung",
            sourceDescription: $"{src} — Feld (an der Klappe)", typeHint: IoPointType.FireDamperFeedback);
        add($"{prefix}-GZ", "Endlage ZU", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, name, "Endlagenmeldung",
            sourceDescription: $"{src} — Feld (an der Klappe)", typeHint: IoPointType.FireDamperFeedback);

        // Rauchmelder direkt an der Klappe: eigene Meldung, damit im Wirkschema
        // sichtbar wird, dass diese BSK lokal auslöst und nicht über die BMA.
        if (lokal)
        {
            add($"{prefix}-RM", "Rauchmelder an Klappe", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Stoerung, name, "Lokale Auslösung, potentialfreier Kontakt",
                sourceDescription: $"{src} — Feld (an der Klappe)", typeHint: IoPointType.SmokeDetector);
        }
    }

    // ── Filter ─────────────────────────────────────────────────────────────

    private static void AddFilterIo(string name, AddFunc add)
    {
        var prefix = ShortenName(name);
        add($"{prefix}-PD", "Differenzdruckwächter Filter", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, name, "Filterüberwachung (Verschmutzung)",
            subtype: SensorSubtype.DifferentialPressure, sourceDescription: $"{name} — Feld (am Filter)", typeHint: IoPointType.DifferentialPressureSwitch);
    }

    // ── Lufterhitzer ───────────────────────────────────────────────────────

    private static void AddLufterhitzerIo(string name, string regelTyp, AddFunc add)
    {
        var prefix = ShortenName(name);
        var src = $"{name} / {regelTyp}";
        add($"{prefix}-TE", "Zulufttemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Regelgrösse", SensorSubtype.Temperature, $"{src} — Immer bei Lufterhitzer");
        add($"{prefix}-YH", "Heizventil", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, name, "Stellantrieb 0–10 V", sourceDescription: $"{src} — Immer bei Lufterhitzer");

        if (regelTyp is "Kaskadenregelung (Raum/Zuluft)" or "Raumtemperaturregelung")
            add($"{prefix}-TER", "Raumtemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Führungsgrösse Kaskade", SensorSubtype.Temperature, $"{src} — Raumfühler für {regelTyp}");

        if (regelTyp == "Witterungsgeführte Regelung")
            add($"{prefix}-TEA", "Aussentemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Witterungsführung", SensorSubtype.Temperature, $"{src} — Aussenfühler für Witterungsführung");
    }

    // ── Luftkühler ────────────────────────────────────────────────────────

    private static void AddLuftkuehlerIo(string name, string regelTyp, AddFunc add)
    {
        var prefix = ShortenName(name);
        var src = $"{name} / {regelTyp}";
        add($"{prefix}-TE", "Zulufttemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Regelgrösse", SensorSubtype.Temperature, $"{src} — Immer bei Luftkühler");
        add($"{prefix}-YC", "Kühlventil", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, name, "Stellantrieb 0–10 V", sourceDescription: $"{src} — Immer bei Luftkühler");

        if (regelTyp is "Kaskadenregelung (Raum/Zuluft)" or "Raumtemperaturregelung")
            add($"{prefix}-TER", "Raumtemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Führungsgrösse Kaskade", SensorSubtype.Temperature, $"{src} — Raumfühler für {regelTyp}");

        if (regelTyp == "Witterungsgeführte Regelung")
            add($"{prefix}-TEA", "Aussentemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Witterungsführung", SensorSubtype.Temperature, $"{src} — Aussenfühler für Witterungsführung");
    }

    // ── Befeuchter ────────────────────────────────────────────────────────

    private static void AddBefeuchterIo(string name, string regelTyp, AddFunc add)
    {
        var prefix = ShortenName(name);
        var src = $"{name} / {regelTyp}";
        add($"{prefix}-YB", "Befeuchtungsventil / Dampffreigabe", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, name, "Stellantrieb 0–10 V", sourceDescription: $"{src} — Immer bei Befeuchter");

        switch (regelTyp)
        {
            case "Raumfeuchtesteuerung":
                add($"{prefix}-HER", "Raumfeuchtefühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Regelgrösse", SensorSubtype.Humidity, $"{src} — Raumfühler für Feuchtesteuerung");
                break;
            case "Zuluftfeuchtesteuerung":
                add($"{prefix}-HEZ", "Zuluftfeuchtefühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Regelgrösse", SensorSubtype.Humidity, $"{src} — Zuluftfühler für Feuchtesteuerung");
                break;
            case "Kaskaden-Feuchtesteuerung":
                add($"{prefix}-HER", "Raumfeuchtefühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Führungsgrösse", SensorSubtype.Humidity, $"{src} — Raumfühler als Führungsgrösse");
                add($"{prefix}-HEZ", "Zuluftfeuchtefühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, name, "Folgegrösse Kaskade", SensorSubtype.Humidity, $"{src} — Zuluftfühler als Folgegrösse");
                break;
        }
    }

    // ── WRG ───────────────────────────────────────────────────────────────

    /// <summary>
    /// I/O-Punkte der WRG-Steuerung, abhängig vom WRG-Typ:
    /// Rotor → Drehzahl + Rotationswächter, Plattentauscher → Bypassklappe +
    /// Vereisungsschutz, KVS → Pumpe + Regelventil.
    /// </summary>
    private static void AddWrgIo(WrgTyp typ, bool fortluftBegrenzung, AddFunc add)
    {
        switch (typ)
        {
            case WrgTyp.Rotationswaermetauscher:
            {
                const string src = "WRG-Steuerung (Rotationswärmetauscher)";
                add("B-WRG-XQ", "Betriebsmeldung Rotor", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, "WRG", "Rückmeldung Antrieb", sourceDescription: src, typeHint: IoPointType.OperatingIndicator);
                add("A-WRG-YR", "Drehzahl Rotor", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, "WRG", "0–10 V stufenlos", sourceDescription: src);
                add("B-WRG-SR", "Störung Rotationswächter", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Stoerung, "WRG", "Keilriemen-/Stillstandsüberwachung", sourceDescription: src);
                break;
            }
            case WrgTyp.Plattentauscher:
            {
                const string src = "WRG-Steuerung (Plattenwärmetauscher)";
                add("A-WRG-YB", "Bypassklappe WRG", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, "WRG", "Stellantrieb 0–10 V (Leistungs-/Frostregelung)", sourceDescription: src);
                add("B-WRG-PD", "Vereisungsschutz Differenzdruck", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, "WRG", "Pressostat abluftseitig", SensorSubtype.DifferentialPressure, src);
                if (fortluftBegrenzung)
                    add(FortluftfuehlerWrg, "Fortlufttemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, "WRG", "nach der WRG, Begrenzung auf «FOL min»", SensorSubtype.Temperature, src);
                break;
            }
            case WrgTyp.KVS:
            {
                const string src = "WRG-Steuerung (Kreislaufverbundsystem)";
                add("A-WRG-YP", "Freigabe Pumpe KVS", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Freigabe, "WRG", "Start/Stop Umwälzpumpe", sourceDescription: src);
                add("A-WRG-YV", "Regelventil KVS", IoRichtung.Ausgang, IoSignalTyp.Analog, IoKategorie.Aktor, "WRG", "Stellantrieb 0–10 V", sourceDescription: src);
                add("B-WRG-SP", "Störung Pumpe KVS", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Stoerung, "WRG", "Motorschutz Umwälzpumpe", sourceDescription: src);
                break;
            }
        }
    }

    // ── Standard-Sequenzen ────────────────────────────────────────────────

    /// <summary>Kennung des wasserseitigen Frostschutzfühlers (Rücklauf des Lufterhitzers).</summary>
    public const string FrostwaechterWasser = "B-FW";

    /// <param name="hatWasserErhitzer">
    /// Die Anlage hat einen Lufterhitzer, der Wasser oder Dampf führt. Nur dann gibt es einen
    /// Rücklauf, den der wasserseitige Wächter messen kann.
    /// </param>
    private static void AddFrostschutzIo(AddFunc add, bool hatWasserErhitzer)
    {
        const string src = "Frostschutzsteuerung (global)";
        add("B-FT", "Frostschutzthermostat", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, "WRG / LE", "Auslösetemperatur einstellen", SensorSubtype.Frost, src);
        if (hatWasserErhitzer)
            add(FrostwaechterWasser, "Frostschutzwächter Wasser", IoRichtung.Eingang, IoSignalTyp.Analog, IoKategorie.Sensor, "LE", "Rücklauftemperatur Lufterhitzer", SensorSubtype.Temperature, src);
        add("A-FSM", "Frostschutzstörmeldung", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Stoerung, "DDC", "Alarm Frostschutz ausgelöst", sourceDescription: src);
        add("A-FVL", "Verriegelung Ventilator (Frost)", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Verriegelung, "DDC", "Ventilator bei Frost sperren", sourceDescription: src);
    }

    private static void AddBrandfallIo(AddFunc add)
    {
        const string src = "Brandfallsteuerung (global)";
        add("B-BMA", "Brandfallsignal BMA", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Freigabe, "BMA", "Potentialfreier Kontakt", sourceDescription: src);
        add("A-BFK", "Klappenbefehl Brandfall", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Aktor, "BSK", "Brandschutzklappen schliessen", sourceDescription: src);
        add("A-BFV", "Ventilatoren Stop Brandfall", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Verriegelung, "DDC", "Alle Ventilatoren stoppen", sourceDescription: src);
        add("B-BFR", "Rückmeldung Klappen Brandfall", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Sensor, "BSK", "Klappenstellung kontrollieren", sourceDescription: src, typeHint: IoPointType.FireDamperFeedback);
    }

    private static void AddFreigabeNachlaufIo(AddFunc add)
    {
        const string src = "Freigabe / Nachlauf (global)";
        add("B-FRG", "Freigabe Anlage (Zeitprogramm)", IoRichtung.Eingang, IoSignalTyp.Digital, IoKategorie.Freigabe, "DDC", "Betriebsprogramm / Schaltuhr", sourceDescription: src);
        add("A-NLF", "Nachlauf Ventilator", IoRichtung.Ausgang, IoSignalTyp.Digital, IoKategorie.Betriebsart, "DDC", "Nachlaufzeit nach Abschaltung", sourceDescription: src);
    }

    // ── Preview ───────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a human-readable preview of the IO points that a given RegelTyp
    /// would generate for the specified device type. Used for tooltip display.
    /// </summary>
    public static string PreviewForRegelTyp(
        ApparatTyp typ, string regelTyp, string? antrieb = null, string? ausloesung = null)
    {
        if (string.IsNullOrWhiteSpace(regelTyp)) return "";

        var lines = new List<string>();

        void Add(string bezeichnung, string ioTyp)
            => lines.Add($"  {ioTyp}  {bezeichnung}");

        switch (typ)
        {
            case ApparatTyp.Ventilator:
                Add("Differenzdruckwächter (Feld)", "DI");
                Add("Revisionsschalter (Feld)", "DI");
                Add("Betriebsmeldung (Schaltschrank)", "DI");
                Add("Störmeldung (Schaltschrank)", "DI");
                Add("Freigabe (Schaltschrank)", "DO");
                if (regelTyp is "Druckregelung Staudruck" or "Druckregelung Düsenmessung"
                    or "Druckregelung Aussendruckfühler" or "Drehzahlregelung")
                    Add(VentilatorAntrieb.IstEcMotor(antrieb)
                        ? "Drehzahlsollwert EC-Motor (Feld)"
                        : "Frequenzumrichter (Schaltschrank)", "AO");
                switch (regelTyp)
                {
                    case "Druckregelung Staudruck":
                        Add("Kanaldruckfühler (Staudruck)", "AI");
                        break;
                    case "Druckregelung Düsenmessung":
                        Add("Volumenstrommessung (Einlaufdüse)", "AI");
                        break;
                    case "Druckregelung Aussendruckfühler":
                        Add("Referenzdruckfühler aussen", "AI");
                        break;
                }
                break;

            case ApparatTyp.Lufterhitzer:
                Add("Zulufttemperaturfühler", "AI");
                Add("Heizventil", "AO");
                if (regelTyp is "Kaskadenregelung (Raum/Zuluft)" or "Raumtemperaturregelung")
                    Add("Raumtemperaturfühler", "AI");
                if (regelTyp == "Witterungsgeführte Regelung")
                    Add("Aussentemperaturfühler", "AI");
                break;

            case ApparatTyp.Luftkuehler:
                Add("Zulufttemperaturfühler", "AI");
                Add("Kühlventil", "AO");
                if (regelTyp is "Kaskadenregelung (Raum/Zuluft)" or "Raumtemperaturregelung")
                    Add("Raumtemperaturfühler", "AI");
                if (regelTyp == "Witterungsgeführte Regelung")
                    Add("Aussentemperaturfühler", "AI");
                break;

            case ApparatTyp.Befeuchter:
                Add("Befeuchtungsventil", "AO");
                switch (regelTyp)
                {
                    case "Raumfeuchtesteuerung":
                        Add("Raumfeuchtefühler", "AI");
                        break;
                    case "Zuluftfeuchtesteuerung":
                        Add("Zuluftfeuchtefühler", "AI");
                        break;
                    case "Kaskaden-Feuchtesteuerung":
                        Add("Raumfeuchtefühler", "AI");
                        Add("Zuluftfeuchtefühler", "AI");
                        break;
                }
                break;

            case ApparatTyp.Einstellklappe:
            case ApparatTyp.Jalousieklappe:
            case ApparatTyp.GliederklappeGleichlauf:
            case ApparatTyp.GliederklappeGegenlauf:
                switch (regelTyp)
                {
                    case "Stetig (0–10 V)":
                        Add("Klappenantrieb stetig", "AO");
                        break;
                    case "Auf/Zu":
                        Add("Klappenantrieb Auf/Zu", "DO");
                        Add("Endschalter Klappe AUF", "DI");
                        break;
                    case "Antriebslos":
                        return "Keine I/O-Punkte (manuelle Klappe).";
                }
                break;

            case ApparatTyp.Brandschutzklappe:
                if (regelTyp == "Motorisch (Federrücklauf)")
                {
                    Add("Ansteuerung Brandschutzklappe", "DO");
                    Add("Endlage AUF", "DI");
                    Add("Endlage ZU", "DI");
                    if (BskAusloesung.IstLokalerRauchmelder(ausloesung))
                        Add("Rauchmelder an Klappe (Feld)", "DI");
                }
                else if (regelTyp == "Antriebslos (Schmelzlot)")
                {
                    return "Keine I/O-Punkte (Schmelzlot-Auslösung).";
                }
                break;

            case ApparatTyp.Mischbox:
                switch (regelTyp)
                {
                    case "Stetig (0–10 V)":
                        Add("Klappenantrieb Aussenluft", "AO");
                        Add("Klappenantrieb Umluft", "AO");
                        break;
                    case "Auf/Zu":
                        Add("Klappenantrieb Aussenluft Auf/Zu", "DO");
                        Add("Klappenantrieb Umluft Auf/Zu", "DO");
                        break;
                    case "Antriebslos":
                        return "Keine I/O-Punkte (Klappen ohne Antrieb).";
                }
                break;
        }

        if (lines.Count == 0) return "";
        return $"{lines.Count} I/O-Punkte:\n" + string.Join("\n", lines);
    }

    // ── Hilfsfunktionen ───────────────────────────────────────────────────

    private static string ShortenName(string displayName)
    {
        // Ersten Buchstaben der ersten zwei Wörter + letztes Wort als Tag-Präfix
        var parts = displayName.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "DEV";
        if (parts.Length == 1) return parts[0].Length > 6 ? parts[0][..6] : parts[0];
        // z.B. "Ventilator ZUL" → "Vent-ZUL", "Lufterhitzer ZUL 1" → "LE-ZUL1"
        var first = parts[0].Length > 4 ? parts[0][..4] : parts[0];
        var last = parts[^1];
        var prefix = $"{first}-{last}";
        return prefix.Length > 10 ? prefix[..10] : prefix;
    }

    /// <summary>
    /// Kürzel eines Apparats, das noch kein anderer trägt: das gekürzte, solange es frei ist,
    /// sonst das ungekürzte («Luft-(ZUL13)»), notfalls mit laufender Nummer.
    /// </summary>
    private static string EindeutigesKuerzel(string gekuerzt, string displayName, HashSet<string> vergeben)
    {
        if (vergeben.Add(gekuerzt))
            return gekuerzt;

        var parts = displayName.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        var lang = parts.Length >= 2
            ? $"{(parts[0].Length > 4 ? parts[0][..4] : parts[0])}-{parts[^1]}"
            : gekuerzt;

        var kandidat = lang;
        for (int i = 2; !vergeben.Add(kandidat); i++)
            kandidat = $"{lang}-{i}";
        return kandidat;
    }
}
