using System;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Models;

/// <summary>Geregelte Grösse eines Regelkreises.</summary>
public enum Regelgroesse
{
    Zulufttemperatur,
    Feuchte,
    Volumenstrom,
    Frostschutz,
    Taupunkt,
    MaxZuluftfeuchte,
}

/// <summary>Art des Reglers (Schaltung).</summary>
public enum ReglerArt
{
    /// <summary>Ein Regler, eine Stellgrösse.</summary>
    Einzel,
    /// <summary>Führungsregler (z. B. Raum) gibt Sollwert des Folgereglers vor.</summary>
    Kaskade,
    /// <summary>Ein Regler führt mehrere Stellglieder im Split-Range nacheinander.</summary>
    Sequenz,
    /// <summary>Überlagerter Begrenzer/Wächter mit Vorrang (Frost, Taupunkt, max. Feuchte).</summary>
    Begrenzer,
}

/// <summary>Rolle eines Endpunkts im Regelkreis.</summary>
public enum EndpointRolle { Messgroesse, Stellglied, Fuehrung }

/// <summary>Betriebsarten (gespiegelt aus <see cref="OperatingModeConfig"/>).</summary>
public enum Betriebsart { Aus, Komfort, Reduziert, Nacht, Sommer, Winter, Hand, Frostschutz, Brandfall }

/// <summary>Endpunkt eines Regelkreises (Sensor oder Anbindung an ein Gerät).</summary>
public sealed class RegelkreisEndpoint
{
    /// <summary>Geräte-ID, an die der Endpunkt visuell angebunden wird (null = systemweit/WRG).</summary>
    public int? DeviceId { get; init; }
    public string Label { get; init; } = "";
    public EndpointRolle Rolle { get; init; }
    public SensorSubtype? SensorSubtype { get; init; }
}

/// <summary>Eine Stellgrösse in der (Split-Range-)Sequenz eines Regelkreises.</summary>
public sealed class Stellglied
{
    public int? DeviceId { get; init; }
    public string Label { get; init; } = "";
    /// <summary>Reihenfolge in der Sequenz (1 = niedrigste Reglerausgangs-Anforderung).</summary>
    public int Reihenfolge { get; init; }
    /// <summary>Reglerausgangs-Bereich in % (Split-Range), in dem dieses Stellglied moduliert.</summary>
    public double SplitVon { get; init; }
    public double SplitBis { get; init; }
}

/// <summary>
/// Ein abgeleiteter Regelkreis: Messgröße → Regler → Stellgrösse(n), inkl. Kaskade,
/// Sequenz/Split-Range und überlagerten Begrenzern. Wird von <c>RegelkreisBuilder</c> aus den
/// vorhandenen Sequenz-Definitionen erzeugt.
/// </summary>
public sealed class Regelkreis
{
    /// <summary>Stabiler Schlüssel (für betriebsartabhängige Sollwert-Overrides).</summary>
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public Regelgroesse Regelgroesse { get; init; }
    public ReglerArt ReglerArt { get; init; }
    /// <summary>Regler-Kürzel im Schema (TC=Temp, MC=Feuchte, FC=Volumenstrom, TS=Sicherheit).</summary>
    public string ReglerKuerzel { get; init; } = "TC";

    public RegelkreisEndpoint? Messgroesse { get; init; }
    public RegelkreisEndpoint? KaskadeFuehrung { get; init; }
    public IReadOnlyList<Stellglied> Stellglieder { get; init; } = Array.Empty<Stellglied>();

    public bool IstBegrenzer { get; init; }
    /// <summary>Vorrang für Begrenzer (höher = überlagert stärker). 0 für normale Kreise.</summary>
    public int Vorrang { get; init; }

    public double? DefaultSollwert { get; init; }
    public string SollwertEinheit { get; init; } = "°C";
}

/// <summary>Betriebsartabhängiger Sollwert-Override für einen Regelkreis (persistiert).</summary>
public sealed class RegelkreisSollwertOverride
{
    /// <summary>Stabiler Regelkreis-Schlüssel (<see cref="Regelkreis.Key"/>).</summary>
    public string Key { get; set; } = "";
    public List<BetriebsartSollwert> Werte { get; set; } = new();
}

/// <summary>Ein Sollwert für eine bestimmte Betriebsart.</summary>
public sealed class BetriebsartSollwert
{
    public Betriebsart Betriebsart { get; set; }
    public double Sollwert { get; set; }
}

/// <summary>Hilfsfunktionen rund um Betriebsarten.</summary>
public static class Betriebsarten
{
    /// <summary>Liefert die im Konzept aktiven Betriebsarten (für Sollwert-Tabellen/Spalten).</summary>
    public static IReadOnlyList<Betriebsart> Active(OperatingModeConfig m)
    {
        var list = new List<Betriebsart>();
        if (m.Komfort) list.Add(Betriebsart.Komfort);
        if (m.Reduziert) list.Add(Betriebsart.Reduziert);
        if (m.Nacht) list.Add(Betriebsart.Nacht);
        if (m.Sommer) list.Add(Betriebsart.Sommer);
        if (m.Winter) list.Add(Betriebsart.Winter);
        if (m.Hand) list.Add(Betriebsart.Hand);
        return list;
    }
}
