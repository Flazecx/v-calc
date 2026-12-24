using System;
using System.Collections.Generic;
using System.Windows;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Schema;

public static class HvacSymbolGeometry
{
    // Die Symbole sind in HvacSchemaSymbols konstruktiv aufgebaut. Die älteren Methoden
    // in dieser Klasse bleiben für Gerät und Umluft-Abgriff erhalten.
    public static HvacSymbolData GetSymbol(ApparatTyp typ, string? bauart = null) => typ switch
    {
        ApparatTyp.Ventilator => HvacSchemaSymbols.Ventilator(),
        ApparatTyp.Lufterhitzer => HvacSchemaSymbols.Lufterhitzer(),
        ApparatTyp.Luftkuehler => HvacSchemaSymbols.Luftkuehler(),
        ApparatTyp.Befeuchter => BefeuchterByBauart(bauart),
        ApparatTyp.Schalldaempfer => HvacSchemaSymbols.Schalldaempfer(),
        ApparatTyp.Filter => FilterByBauart(bauart),
        ApparatTyp.Tropfenabscheider => HvacSchemaSymbols.Tropfenabscheider(),
        ApparatTyp.Leerteil => HvacSchemaSymbols.Leerteil(),
        ApparatTyp.Geraet => Geraet(),                       // einfaches Kastensymbol
        ApparatTyp.Mischbox => HvacSchemaSymbols.Mischbox(),
        ApparatTyp.UmluftAbgriff => UmluftAbgriff(),         // einfaches Kastensymbol
        ApparatTyp.Wetterschutzgitter => HvacSchemaSymbols.Wetterschutzgitter(),
        ApparatTyp.Regenhut => HvacSchemaSymbols.Regenhut(),
        ApparatTyp.Einstellklappe => HvacSchemaSymbols.Einstellklappe(),
        ApparatTyp.Jalousieklappe => HvacSchemaSymbols.Jalousieklappe(),
        ApparatTyp.GliederklappeGleichlauf => HvacSchemaSymbols.GliederklappeGleichlauf(),
        ApparatTyp.GliederklappeGegenlauf => HvacSchemaSymbols.GliederklappeGegenlauf(),
        ApparatTyp.Brandschutzklappe => HvacSchemaSymbols.Brandschutzklappe(),
        _ => DefaultBox(),
    };

    private static HvacSymbolData BefeuchterByBauart(string? bauart) => bauart switch
    {
        ApparatBauart.LuftwaescherGleich2 => HvacSchemaSymbols.BefeuchterLuftwaescherGleich2(),
        ApparatBauart.LuftwaescherGegen2 => HvacSchemaSymbols.BefeuchterLuftwaescherGegen2(),
        ApparatBauart.Dampfbefeuchter => HvacSchemaSymbols.BefeuchterDampf(),
        ApparatBauart.Mattenbefeuchter => HvacSchemaSymbols.BefeuchterMatten(),
        _ => HvacSchemaSymbols.BefeuchterLuftwaescher(),       // Default = Luftwäscher
    };

    private static HvacSymbolData FilterByBauart(string? bauart) => bauart switch
    {
        ApparatBauart.Elektrofilter => HvacSchemaSymbols.FilterElektro(),
        ApparatBauart.Fettfilter => HvacSchemaSymbols.FilterFett(),
        _ => HvacSchemaSymbols.FilterFeinstaub(),              // Default = Feinstaubfilter
    };

    public static HvacSymbolData GetWrgSymbol(WrgTyp typ) => typ switch
    {
        WrgTyp.Plattentauscher => HvacSchemaSymbols.WrgPlatte(),
        WrgTyp.Rotationswaermetauscher => HvacSchemaSymbols.WrgRotor(),
        WrgTyp.KVS => HvacSchemaSymbols.WrgKvs(),
        _ => HvacSchemaSymbols.WrgPlatte(),
    };

    /// <summary>
    /// MSRL-Symbol für einen IO-Punkt, oder <c>null</c> für rein
    /// digitale Funktionen ohne Glyph (Freigabe/Störung/Betriebsmeldung/Endschalter/BSK-Rückmeldung) —
    /// diese behalten die Box-mit-Kürzel-Darstellung. Bei Aktoren bestimmt der Signaltyp die
    /// Motor-Variante: AO → stetig, DO → 1/0, sonst Standard-Motor.
    /// </summary>
    /// <summary>
    /// Fühler, der an seinem Apparat sitzt statt im Kanal – hängend (Kopf unten, Messstiel nach
    /// oben) oder stehend mit verlängertem Stiel –, oder <c>null</c>, wenn es den Typ so nicht gibt.
    /// </summary>
    /// <param name="hoehe">Gesamthöhe in Symbolmassen.</param>
    public static HvacSymbolData? GetIoSymbolAmApparat(IoPointType type, bool stielOben, double hoehe) => type switch
    {
        IoPointType.TemperatureSensor => HvacSchemaSymbols.TemperaturfuehlerAmApparat(stielOben, hoehe),
        _ => null,
    };

    public static HvacSymbolData? GetIoSymbol(IoPointType type, string? signalType = null) => type switch
    {
        IoPointType.TemperatureSensor => HvacSchemaSymbols.Temperaturfuehler(),
        IoPointType.HumiditySensor => HvacSchemaSymbols.FeuchtefuehlerRelativ(),
        IoPointType.PressureSensor => HvacSchemaSymbols.Druckfuehler(),
        IoPointType.DifferentialPressureSensor => HvacSchemaSymbols.Differenzdruckfuehler(),
        IoPointType.FrostProtectionThermostat => HvacSchemaSymbols.Frostschutzthermostat(),
        IoPointType.AirflowSensor => HvacSchemaSymbols.Luftgeschwindigkeitsfuehler(),
        IoPointType.DamperActuator or IoPointType.ValveActuator => MotorBySignal(signalType),
        // Erweiterte MSRL-Typen
        IoPointType.OutdoorTemperatureSensor => HvacSchemaSymbols.Aussentemperaturfuehler(),
        IoPointType.RoomTemperatureSensor => HvacSchemaSymbols.Raumtemperaturfuehler(),
        IoPointType.AirQualitySensor => HvacSchemaSymbols.Luftqualitaetsfuehler(),
        IoPointType.RotationSpeedSensor => HvacSchemaSymbols.Drehzahlmesser(),
        IoPointType.Thermostat => HvacSchemaSymbols.Thermostat(),
        IoPointType.RoomThermostat => HvacSchemaSymbols.Raumthermostat(),
        IoPointType.Hygrostat => HvacSchemaSymbols.Hygrostat(),
        IoPointType.DifferentialPressureSwitch => HvacSchemaSymbols.Differenzdruckwaechter(),
        IoPointType.RotationSpeedSwitch => HvacSchemaSymbols.Drehzahlwaechter(),
        IoPointType.FlowSwitch => HvacSchemaSymbols.Stroemungswaechter(),
        IoPointType.SetpointAdjuster => HvacSchemaSymbols.EinstellerSollwertgeber(),
        IoPointType.FrequencyConverter => HvacSchemaSymbols.Frequenzumformer(),
        IoPointType.TimeSwitch => HvacSchemaSymbols.Schaltuhr(),
        _ => null,
    };

    private static HvacSymbolData MotorBySignal(string? signalType) => signalType switch
    {
        "AO" => HvacSchemaSymbols.MotorStetig(),
        "DO" => HvacSchemaSymbols.Motor10(),
        _ => HvacSchemaSymbols.Motor(),
    };

    // ──────────────────────────────────────────────────────────────
    // Helper: outer rectangle (used by almost all symbols)
    // ──────────────────────────────────────────────────────────────
    private static void AddBox(List<SymbolLine> lines)
    {
        lines.Add(new(new(0, 0), new(1, 0)));
        lines.Add(new(new(1, 0), new(1, 1)));
        lines.Add(new(new(1, 1), new(0, 1)));
        lines.Add(new(new(0, 1), new(0, 0)));
    }

    // ──────────────────────────────────────────────────────────────
    // Ventilator – Kreis mit Volute/Schnecke (Auslassstutzen)
    // CAD-Ref: Kreis + tangentialer Auslassstutzen nach rechts-oben
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Ventilator()
    {
        var lines = new List<SymbolLine>();

        // Größerer Ventilator, fast vollflächig in der verfügbaren Symbolbox

        var leftX = 0.27;
        var topY = 0.15;
        var bottomY = 0.85;
        var tipX = 0.92;
        var centerY = 0.50;

        lines.Add(new(new(leftX, topY), new(tipX, centerY)));
        lines.Add(new(new(leftX, bottomY), new(tipX, centerY)));
        lines.Add(new(new(leftX, topY), new(leftX, bottomY)));

        var arcs = new List<SymbolArc>
    {
        new(new(0.50, 0.50), 0.42, 0.42, 0, 360),
    };

        return new HvacSymbolData
        {
            Lines = lines,
            Arcs = arcs,
            FitMode = SymbolFitMode.SquareCentered,
            FillFactor = 0.96,
            StretchMode = SymbolStretchMode.UniformOnly,
            PaddingTop = 0.0,
            PaddingBottom = 0.0,
            RequiresBackgroundFill = true,
            // Runder Ventilator → runde Füllung (kein weißes Quadrat in den Ecken).
            BackgroundFillShape = SymbolBackgroundShape.Ellipse
        };
    }
    // ──────────────────────────────────────────────────────────────
    // Lufterhitzer – Diagonal-Schraffur + "+" Marker
    // CAD-Ref: Parallele Diagonallinien (/) + kleines "+" Mitte oben
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Lufterhitzer()
    {
        var lines = new List<SymbolLine>();

        // Inneres Registerrechteck im Verhältnis 2:5 (x:y), volle ViewBox-Füllung
        // ViewBox 2×5, Device 32×74 → (28/70 = 2:5) → symbol füllt exakt den Rahmen.
        lines.Add(new SymbolLine(new(0.00, 0.00), new(2.00, 0.00)));
        lines.Add(new SymbolLine(new(2.00, 0.00), new(2.00, 5.00)));
        lines.Add(new SymbolLine(new(2.00, 5.00), new(0.00, 5.00)));
        lines.Add(new SymbolLine(new(0.00, 5.00), new(0.00, 0.00)));

        // Diagonale
        lines.Add(new SymbolLine(new(0.15, 0.25), new(1.85, 4.75)));

        // kurzes Plus oben rechts
        lines.Add(new SymbolLine(new(1.25, 0.60), new(1.65, 0.60)));
        lines.Add(new SymbolLine(new(1.45, 0.40), new(1.45, 0.80)));

        return new HvacSymbolData
        {
            ViewBoxWidth = 2.0,
            ViewBoxHeight = 5.0,
            Lines = lines,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 1.00,
            PaddingTop = 0.00,
            PaddingBottom = 0.00,
            RequiresBackgroundFill = true
        };
    }

    // Luftkühler – Diagonal-Schraffur + "−" Marker
    // CAD-Ref: Parallele Diagonallinien (\) + waagrechter Strich Mitte unten
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Luftkuehler()
    {
        var lines = new List<SymbolLine>();

        // Inneres Registerrechteck im Verhältnis 2:5 (x:y), volle ViewBox-Füllung
        // ViewBox 2×5, Device 32×74 → (28/70 = 2:5) → symbol füllt exakt den Rahmen.
        lines.Add(new SymbolLine(new(0.00, 0.00), new(2.00, 0.00)));
        lines.Add(new SymbolLine(new(2.00, 0.00), new(2.00, 5.00)));
        lines.Add(new SymbolLine(new(2.00, 5.00), new(0.00, 5.00)));
        lines.Add(new SymbolLine(new(0.00, 5.00), new(0.00, 0.00)));

        // Diagonale
        lines.Add(new SymbolLine(new(0.15, 4.75), new(1.85, 0.25)));

        // kurzes Minus oben rechts
        lines.Add(new SymbolLine(new(0.35, 0.60), new(0.75, 0.60)));

        return new HvacSymbolData
        {
            ViewBoxWidth = 2.0,
            ViewBoxHeight = 5.0,
            Lines = lines,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 1.00,
            PaddingTop = 0.00,
            PaddingBottom = 0.00,
            RequiresBackgroundFill = true
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Befeuchter / Sprühbefeuchter
    // Normsymbol: Rechteck mit Sprühlanze links, Düsen-V-Muster,
    //             und Tropfenfeld rechts (kurze vertikale Striche)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Befeuchter()
    {
        var lines = new List<SymbolLine>();

        // Rahmen 5×4
        lines.Add(new SymbolLine(new(0.00, 0.00), new(5.00, 0.00)));
        lines.Add(new SymbolLine(new(5.00, 0.00), new(5.00, 4.00)));
        lines.Add(new SymbolLine(new(5.00, 4.00), new(0.00, 4.00)));
        lines.Add(new SymbolLine(new(0.00, 4.00), new(0.00, 0.00)));

        // Sprühlanze (vertikale Leitung links)
        lines.Add(new SymbolLine(new(0.80, 0.50), new(0.80, 3.50)));

        // Drei Düsen-V nach rechts (Sprühbild)
        lines.Add(new SymbolLine(new(0.80, 0.90), new(1.30, 0.50)));
        lines.Add(new SymbolLine(new(0.80, 0.90), new(1.30, 1.30)));

        lines.Add(new SymbolLine(new(0.80, 2.00), new(1.30, 1.60)));
        lines.Add(new SymbolLine(new(0.80, 2.00), new(1.30, 2.40)));

        lines.Add(new SymbolLine(new(0.80, 3.10), new(1.30, 2.70)));
        lines.Add(new SymbolLine(new(0.80, 3.10), new(1.30, 3.50)));

        // Tropfenfeld: kurze vertikale Striche (Sprühnebel / Wasserfall)
        // Spalte 1
        lines.Add(new SymbolLine(new(2.10, 0.70), new(2.10, 1.10)));
        lines.Add(new SymbolLine(new(2.10, 1.80), new(2.10, 2.20)));
        lines.Add(new SymbolLine(new(2.10, 2.90), new(2.10, 3.30)));
        // Spalte 2
        lines.Add(new SymbolLine(new(2.90, 0.90), new(2.90, 1.30)));
        lines.Add(new SymbolLine(new(2.90, 2.00), new(2.90, 2.40)));
        lines.Add(new SymbolLine(new(2.90, 3.10), new(2.90, 3.50)));
        // Spalte 3
        lines.Add(new SymbolLine(new(3.70, 0.70), new(3.70, 1.10)));
        lines.Add(new SymbolLine(new(3.70, 1.80), new(3.70, 2.20)));
        lines.Add(new SymbolLine(new(3.70, 2.90), new(3.70, 3.30)));

        return new HvacSymbolData
        {
            ViewBoxWidth = 5.0,
            ViewBoxHeight = 4.0,
            Lines = lines,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 1.00,
            PaddingTop = 0.00,
            PaddingBottom = 0.00,
            RequiresBackgroundFill = true
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Schalldämpfer – 3 horizontale Kulissen
    // Normsymbol: Schmales Rechteck mit 3 horizontalen Trennlinien
    //             (Absorptionskulissen im Kanal)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Schalldaempfer()
    {
        var lines = new List<SymbolLine>();

        // Schmaler Rahmen 1.2×5
        lines.Add(new(new(0, 0), new(1.2, 0)));
        lines.Add(new(new(1.2, 0), new(1.2, 5)));
        lines.Add(new(new(1.2, 5), new(0, 5)));
        lines.Add(new(new(0, 5), new(0, 0)));

        // 3 horizontale Kulissen-Linien
        lines.Add(new(new(0, 1.25), new(1.2, 1.25)));
        lines.Add(new(new(0, 2.50), new(1.2, 2.50)));
        lines.Add(new(new(0, 3.75), new(1.2, 3.75)));

        return new HvacSymbolData
        {
            ViewBoxWidth = 1.2,
            ViewBoxHeight = 5.0,
            Lines = lines,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 1.00,
            PaddingTop = 0.00,
            PaddingBottom = 0.00,
            RequiresBackgroundFill = true
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Filter – Seitliches V / Chevron
    // Normsymbol: Rechteck mit V-Linie in Strömungsrichtung.
    // Default: Spitze nach rechts (>). Wird für ABL/FOL per
    // FlipHorizontal am HvacSymbolControl gespiegelt (<).
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Filter()
    {
        var lines = new List<SymbolLine>();

        // Rahmen 2×5
        lines.Add(new SymbolLine(new(0.00, 0.00), new(2.00, 0.00)));
        lines.Add(new SymbolLine(new(2.00, 0.00), new(2.00, 5.00)));
        lines.Add(new SymbolLine(new(2.00, 5.00), new(0.00, 5.00)));
        lines.Add(new SymbolLine(new(0.00, 5.00), new(0.00, 0.00)));

        // V-Chevron: Spitze rechts (>)
        lines.Add(new SymbolLine(new(0.20, 0.20), new(1.80, 2.50)));
        lines.Add(new SymbolLine(new(1.80, 2.50), new(0.20, 4.80)));

        return new HvacSymbolData
        {
            ViewBoxWidth = 2.0,
            ViewBoxHeight = 5.0,
            Lines = lines,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 1.00,
            PaddingTop = 0.00,
            PaddingBottom = 0.00,
            RequiresBackgroundFill = true
        };
    }
    
    // ──────────────────────────────────────────────────────────────
    // Tropfenabscheider – Zickzack-Prallbleche
    // Normsymbol: Rechteck mit vertikalen Zickzack-Wellplatten
    //             (Prallbleche zur Tropfenabscheidung)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Tropfenabscheider()
    {
        var lines = new List<SymbolLine>();

        // Rahmen 2×5
        lines.Add(new SymbolLine(new(0.00, 0.00), new(2.00, 0.00)));
        lines.Add(new SymbolLine(new(2.00, 0.00), new(2.00, 5.00)));
        lines.Add(new SymbolLine(new(2.00, 5.00), new(0.00, 5.00)));
        lines.Add(new SymbolLine(new(0.00, 5.00), new(0.00, 0.00)));

        // Drei vertikale Zickzack-Wellplatten
        var polylines = new List<SymbolPolyline>
        {
            new(new List<Point>
            {
                new(0.25, 0.20), new(0.65, 0.75), new(0.25, 1.30),
                new(0.65, 1.85), new(0.25, 2.40), new(0.65, 2.95),
                new(0.25, 3.50), new(0.65, 4.05), new(0.25, 4.60),
            }),
            new(new List<Point>
            {
                new(0.70, 0.20), new(1.10, 0.75), new(0.70, 1.30),
                new(1.10, 1.85), new(0.70, 2.40), new(1.10, 2.95),
                new(0.70, 3.50), new(1.10, 4.05), new(0.70, 4.60),
            }),
            new(new List<Point>
            {
                new(1.15, 0.20), new(1.55, 0.75), new(1.15, 1.30),
                new(1.55, 1.85), new(1.15, 2.40), new(1.55, 2.95),
                new(1.15, 3.50), new(1.55, 4.05), new(1.15, 4.60),
            }),
        };

        return new HvacSymbolData
        {
            ViewBoxWidth = 2.0,
            ViewBoxHeight = 5.0,
            Lines = lines,
            Polylines = polylines,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 1.00,
            PaddingTop = 0.00,
            PaddingBottom = 0.00,
            RequiresBackgroundFill = true
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Leerteil – Leeres Rechteck
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Leerteil()
    {
        var lines = new List<SymbolLine>();
        AddBox(lines);
        return new HvacSymbolData { Lines = lines };
    }

    // ──────────────────────────────────────────────────────────────
    // Gerät – Rechteck mit X-Kreuz (allgemeines Gerät)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Geraet()
    {
        var lines = new List<SymbolLine>();
        AddBox(lines);
        // X cross corner-to-corner
        lines.Add(new(new(0.0, 0.0), new(1.0, 1.0)));
        lines.Add(new(new(1.0, 0.0), new(0.0, 1.0)));
        return new HvacSymbolData { Lines = lines };
    }

    // ──────────────────────────────────────────────────────────────
    // Mischbox / Umluftklappe – Einstellklappe
    // CAD-Ref: Rechteck mit einer einzelnen Diagonale (Klappenblatt)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Mischbox()
    {
        var lines = new List<SymbolLine>();
        // Single diagonal (damper blade)
        lines.Add(new(new(0.15, 0.85), new(0.85, 0.15)));
        return new HvacSymbolData
        {
            Lines = lines,
            FitMode = SymbolFitMode.WideCentered,
            FillFactor = 0.96,
            StretchMode = SymbolStretchMode.UniformOnly,
        };
    }

    // ──────────────────────────────────────────────────────────────
    // UmluftAbgriff – T-Abzweig mit Pfeil
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData UmluftAbgriff()
    {
        var lines = new List<SymbolLine>();
        // T-junction: horizontal bar + vertical down with arrowhead
        lines.Add(new(new(0.15, 0.4), new(0.85, 0.4)));
        lines.Add(new(new(0.5, 0.4), new(0.5, 0.85)));
        // Arrowhead
        lines.Add(new(new(0.40, 0.72), new(0.5, 0.85)));
        lines.Add(new(new(0.60, 0.72), new(0.5, 0.85)));
        return new HvacSymbolData { Lines = lines };
    }

    // ──────────────────────────────────────────────────────────────
    // Wetterschutzgitter – Gerahmtes Lamellengitter
    // Normsymbol: Rahmen mit Seitenholmen und geneigten Lamellen
    //             (Regenabweisende Schrägstellung)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Wetterschutzgitter()
    {
        var lines = new List<SymbolLine>();

        // Rahmen 2×5
        lines.Add(new SymbolLine(new(0.00, 0.00), new(2.00, 0.00)));
        lines.Add(new SymbolLine(new(2.00, 0.00), new(2.00, 5.00)));
        lines.Add(new SymbolLine(new(2.00, 5.00), new(0.00, 5.00)));
        lines.Add(new SymbolLine(new(0.00, 5.00), new(0.00, 0.00)));

        // 5 geneigte Lamellen (Regenabweisend: links tiefer als rechts)
        lines.Add(new SymbolLine(new(0.00, 1.05), new(2.00, 0.65)));
        lines.Add(new SymbolLine(new(0.00, 1.90), new(2.00, 1.50)));
        lines.Add(new SymbolLine(new(0.00, 2.75), new(2.00, 2.35)));
        lines.Add(new SymbolLine(new(0.00, 3.60), new(2.00, 3.20)));
        lines.Add(new SymbolLine(new(0.00, 4.45), new(2.00, 4.05)));

        return new HvacSymbolData
        {
            ViewBoxWidth = 2.0,
            ViewBoxHeight = 5.0,
            Lines = lines,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 1.00,
            PaddingTop = 0.00,
            PaddingBottom = 0.00,
            RequiresBackgroundFill = true
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Fallback – einfaches Rechteck
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData DefaultBox()
    {
        var lines = new List<SymbolLine>();
        AddBox(lines);
        return new HvacSymbolData { Lines = lines };
    }

    // ══════════════════════════════════════════════════════════════
    //  WRG-Symbolfamilie
    // ══════════════════════════════════════════════════════════════

    // ──────────────────────────────────────────────────────────────
    // WRG Plattenwärmetauscher – Kreuzstrom-Diagonalen
    // Normsymbol: Rechteck mit zwei sich kreuzenden Diagonalen
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData WrgPlatte()
    {
        var lines = new List<SymbolLine>();
        AddBox(lines);

        // Kreuzende Diagonalen (Gegenstrom-Platte)
        lines.Add(new(new(0.0, 0.0), new(1.0, 1.0)));
        lines.Add(new(new(0.0, 1.0), new(1.0, 0.0)));

        return new HvacSymbolData
        {
            Lines = lines,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 0.94,
            StretchMode = SymbolStretchMode.UniformOnly,
        };
    }

    // ──────────────────────────────────────────────────────────────
    // WRG Rotationswärmetauscher – Kreis mit Teilungslinie
    // Normsymbol: Kreis im Rechteck + vertikale Achse + Drehpfeil
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData WrgRotor()
    {
        var lines = new List<SymbolLine>();
        AddBox(lines);

        // Vertikale Teilungslinie (Rotortrennung)
        lines.Add(new(new(0.50, 0.05), new(0.50, 0.95)));

        // Kleiner Drehpfeil: Bogen oben rechts, Pfeilspitze
        lines.Add(new(new(0.60, 0.18), new(0.68, 0.14)));
        lines.Add(new(new(0.60, 0.18), new(0.62, 0.10)));

        var arcs = new List<SymbolArc>
        {
            // Rotorkreis
            new(new(0.50, 0.50), 0.38, 0.38, 0, 360),
            // Drehpfeil-Bogen (kleiner Bogen oben rechts)
            new(new(0.50, 0.28), 0.14, 0.14, -90, -120),
        };

        return new HvacSymbolData
        {
            Lines = lines,
            Arcs = arcs,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 0.94,
            StretchMode = SymbolStretchMode.UniformOnly,
        };
    }

    // ──────────────────────────────────────────────────────────────
    // WRG KVS (Kreislaufverbundsystem) – Zwei U-Bögen + Verbindung
    // Normsymbol: Zwei getrennte Register (oben/unten) mit
    // Rohrleitungssymbol (Verbindungslinie mit Pumpenkreis)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData WrgKvs()
    {
        var lines = new List<SymbolLine>();
        AddBox(lines);

        // Oberes Register (Schraffur-Strich, gleiche Richtung wie Heizer)
        lines.Add(new(new(0.20, 0.12), new(0.80, 0.38)));

        // Unteres Register (parallel)
        lines.Add(new(new(0.20, 0.62), new(0.80, 0.88)));

        // Verbindungsleitung rechts (vertikal)
        lines.Add(new(new(0.82, 0.38), new(0.82, 0.62)));

        // Verbindungsleitung links (vertikal)
        lines.Add(new(new(0.18, 0.38), new(0.18, 0.62)));

        // Kleiner Pumpenkreis mittig auf der rechten Verbindung
        var arcs = new List<SymbolArc>
        {
            new(new(0.82, 0.50), 0.06, 0.06, 0, 360),
        };

        return new HvacSymbolData
        {
            Lines = lines,
            Arcs = arcs,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 0.94,
            StretchMode = SymbolStretchMode.UniformOnly,
        };
    }

    // ══════════════════════════════════════════════════════════════
    //  Klappenfamilie
    // ══════════════════════════════════════════════════════════════

    // ──────────────────────────────────────────────────────────────
    // Einstellklappe – Ein einzelnes Klappenblatt (Diagonale)
    // Normsymbol: Einzelne Schräglinie im Kanalquerschnitt
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Einstellklappe()
    {
        var lines = new List<SymbolLine>
        {
            new(new(0.20, 0.85), new(0.80, 0.15)),
        };

        return new HvacSymbolData
        {
            Lines = lines,
            FitMode = SymbolFitMode.WideCentered,
            FillFactor = 0.96,
            StretchMode = SymbolStretchMode.UniformOnly,
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Jalousieklappe – Mehrere parallele Klappenblätter
    // Normsymbol: 3 parallele Schräglinien (Lamellenpaket)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData Jalousieklappe()
    {
        var lines = new List<SymbolLine>
        {
            new(new(0.25, 0.82), new(0.55, 0.12)),
            new(new(0.38, 0.82), new(0.68, 0.12)),
            new(new(0.50, 0.82), new(0.80, 0.12)),
        };

        return new HvacSymbolData
        {
            Lines = lines,
            FitMode = SymbolFitMode.WideCentered,
            FillFactor = 0.96,
            StretchMode = SymbolStretchMode.UniformOnly,
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Gliederklappe Gleichlauf – Zwei Blätter, gleiche Richtung
    // Normsymbol: Zwei parallele Diagonalen (gleiche Neigung)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData GliederklappeGleichlauf()
    {
        var lines = new List<SymbolLine>
        {
            // Obere Klappe
            new(new(0.20, 0.62), new(0.80, 0.15)),
            // Untere Klappe (gleiche Richtung)
            new(new(0.20, 0.85), new(0.80, 0.38)),
        };

        return new HvacSymbolData
        {
            Lines = lines,
            FitMode = SymbolFitMode.WideCentered,
            FillFactor = 0.96,
            StretchMode = SymbolStretchMode.UniformOnly,
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Gliederklappe Gegenlauf – Zwei Blätter, gegenläufig
    // Normsymbol: Zwei Diagonalen in Chevron-Form (> Spitze rechts),
    // oberes Blatt ↘, unteres Blatt ↗ – konvergierend zur Mitte
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData GliederklappeGegenlauf()
    {
        var lines = new List<SymbolLine>
        {
            // Oberes Blatt: links oben → rechts Mitte (↘)
            new(new(0.20, 0.15), new(0.80, 0.50)),
            // Unteres Blatt: links unten → rechts Mitte (↗) – gegenläufig
            new(new(0.20, 0.85), new(0.80, 0.50)),
        };

        return new HvacSymbolData
        {
            Lines = lines,
            FitMode = SymbolFitMode.WideCentered,
            FillFactor = 0.96,
            StretchMode = SymbolStretchMode.UniformOnly,
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Brandschutzklappe (BSK) – Klappenblatt + Auslösekreis
    // Normsymbol: Diagonale (Klappenblatt) + kleiner Kreis
    // (Schmelzlot / Auslösemechanismus)
    // ──────────────────────────────────────────────────────────────
    private static HvacSymbolData BrandschutzKlappe()
    {
        var lines = new List<SymbolLine>
        {
            // Klappenblatt
            new(new(0.20, 0.85), new(0.80, 0.15)),
        };

        var arcs = new List<SymbolArc>
        {
            // Auslösekreis (Schmelzlot) rechts oben
            new(new(0.78, 0.20), 0.10, 0.10, 0, 360),
        };

        return new HvacSymbolData
        {
            Lines = lines,
            Arcs = arcs,
            FitMode = SymbolFitMode.WideCentered,
            FillFactor = 0.96,
            StretchMode = SymbolStretchMode.UniformOnly,
        };
    }
}
