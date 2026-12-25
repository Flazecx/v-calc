using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ------------------------------------------------------------
    // Layout / Schema-Geometrie
    // ------------------------------------------------------------

    // Schema-Geometrie: Linien links weiter nach links, rechts weiter nach rechts
    // -> Muss konsistent mit den Track-Linien in SchemaView.xaml sein.
    private readonly Dictionary<Medium, MovementLimit> _baseLimits = new()
    {
        { Medium.Aussenluft, new MovementLimit(40,   600,  50)  },
        { Medium.Abluft,     new MovementLimit(810, 1260,  50)  },
        { Medium.Zuluft,     new MovementLimit(810, 1260,  150) },
        { Medium.Fortluft,   new MovementLimit(40,   600,  150) },
    };

    // Unidirektionale Anlagen: ein durchgehender Luftweg auf EINER Höhe, Einlass links → Raum rechts.
    private const double UnidirectionalYLine = 100;
    private static readonly MovementLimit _uniLeft  = new(40,  640, UnidirectionalYLine);
    private static readonly MovementLimit _uniRight = new(660, 1260, UnidirectionalYLine);

    public MovementLimit GetLimit(Medium m)
    {
        // Unidirektional: nur das jeweilige Medienpaar, beide auf einer Linie.
        switch (AnlagenArt)
        {
            case AnlagenArt.NurZuluft:
                if (m == Medium.Aussenluft) return _uniLeft;   // Einlass (links)
                if (m == Medium.Zuluft)     return _uniRight;  // zum Raum (rechts)
                break;
            case AnlagenArt.NurAbluft:
                if (m == Medium.Abluft)   return _uniLeft;     // aus dem Raum (links)
                if (m == Medium.Fortluft) return _uniRight;    // Auslass (rechts)
                break;
        }

        // Zu-/Abluft: bei Rotor/KVS wird rechts “getauscht”
        if (SelectedWrgTyp is WrgTyp.Rotationswaermetauscher or WrgTyp.KVS)
        {
            if (m == Medium.Abluft) return _baseLimits[Medium.Zuluft];
            if (m == Medium.Zuluft) return _baseLimits[Medium.Abluft];
        }
        return _baseLimits[m];
    }

    /// <summary>Das zweite Medium desselben Luftwegs (AUL ↔ ZUL, ABL ↔ FOL).</summary>
    private static Medium PartnerMedium(Medium medium) => medium switch
    {
        Medium.Aussenluft => Medium.Zuluft,
        Medium.Zuluft => Medium.Aussenluft,
        Medium.Abluft => Medium.Fortluft,
        _ => Medium.Abluft
    };

    /// <summary>
    /// Liegt das Gerät im Schema rechts von der Spur dieses Mediums? Das Gerät sitzt
    /// zwischen den beiden Spuren eines Luftwegs (AUL/ZUL bzw. ABL/FOL).
    /// </summary>
    private bool IsUnitRightOf(Medium medium)
    {
        var own = GetLimit(medium);
        var other = GetLimit(PartnerMedium(medium));
        return other.XMin + other.XMax > own.XMin + own.XMax;
    }

    /// <summary>
    /// Gezeichnete Luftrichtung eines Mediums: <c>true</c> = von links nach rechts.
    /// Aussen- und Abluft strömen zum Gerät hin, Zu- und Fortluft vom Gerät weg. Die
    /// Richtung folgt damit aus der Lage der Spuren und stimmt für jede Anlagenart –
    /// auch für die reine Abluftanlage, die Abluft und Fortluft von links nach rechts zeichnet.
    /// Rechnung, Druckverlust-Tabelle und Schall nutzen dieselbe Richtung.
    /// </summary>
    internal bool FlowsLeftToRight(Medium medium)
    {
        var towardsUnit = medium is Medium.Aussenluft or Medium.Abluft;
        return towardsUnit == IsUnitRightOf(medium);
    }

    /// <summary>Apparate eines Mediums in Luftrichtung – dieselbe Ordnung wie im Rechenkern.</summary>
    internal List<DeviceViewModel> DevicesInFlowOrder(Medium medium)
    {
        var devices = Devices.Where(d => d.Medium == medium);

        return (FlowsLeftToRight(medium)
            ? devices.OrderBy(d => d.X).ThenBy(d => d.Id)
            : devices.OrderByDescending(d => d.X).ThenByDescending(d => d.Id)).ToList();
    }

    // Y-Lage pro Gerät:
    // - Standard: auf der jeweiligen Spur
    // - Mischbox: mittig zwischen ABL- und ZUL-Spur (damit nur 1 Block für Umluft sichtbar ist)
    private double ResolveYLine(DeviceViewModel d)
    {
        if (d.Typ == ApparatTyp.Mischbox)
        {
            var yAbl = GetLimit(Medium.Abluft).YLine;
            var yZul = GetLimit(Medium.Zuluft).YLine;
            return (yAbl + yZul) / 2.0;
        }

        return GetLimit(d.Medium).YLine;
    }

    private void SnapDeviceToTrack(DeviceViewModel d)
    {
        var yLine = ResolveYLine(d);
        d.Y = Math.Round(yLine - d.Height / 2.0);
    }

    private void SnapAllDevicesToTracks()
    {
        foreach (var d in Devices)
        {
            SnapDeviceToTrack(d);
            d.IsFlowReversed = !FlowsLeftToRight(d.Medium);
        }

        SnapRoomLinksToTracks();
    }

    // ------------------------------------------------------------
    // WRG-Block Geometrie (im Schema)
    // ------------------------------------------------------------

    [ObservableProperty] private double wrgX = 345;     // oder berechnet
    [ObservableProperty] private double wrgY = 0;
    [ObservableProperty] private double wrgHeight = 70; // muss zur echten Control-Höhe passen
    [ObservableProperty] private double wrgWidth = 180;

    public double WrgXRight => WrgX + WrgWidth;
    partial void OnWrgXChanged(double value) => OnPropertyChanged(nameof(WrgXRight));
    partial void OnWrgWidthChanged(double value) => OnPropertyChanged(nameof(WrgXRight));

    private const double WRG_Y_OVERLAP = 6.0; // kleine Überlappung, damit keine optische Lücke

    // Grösse je WRG-Art (unabhängig voneinander). Die Symbole füllen ihre Zone EXAKT
    // (FillFactor 1, Padding 0), daher liegen ViewBox-Ränder = Zonenränder.
    private const double WrgRotorAspect = HvacSchemaSymbols.WrgRotorBreite / HvacSchemaSymbols.WrgSeite; // 1 : 3
    private const double KvsCoilHeight = 50.0;
    // Das Register-Symbol ist halb so breit wie hoch (HvacSchemaSymbols.WrgKvs). Die Zone ist genau
    // so breit wie das Symbol, damit die Luftlinien an den Registern enden und nicht davor.
    private const double KvsCoilAspect = 0.5;
    // Vor- und Rücklauf liegen beidseits der Mitte, innerhalb der Register (halbe Breite 12.5).
    internal const double KvsRohrAbstand = 11.0;

    // Anschlusslinien-Brüche (gleiche Geometrie für Platte und Rotor):
    // - Platte: Eck-Anschluss-Stutzen liegen bei ViewBox-y-Bruch 0.0625 (oben) / 0.9375 (unten).
    // - Rotor: die INNEREN Grenzlinien liegen ebenfalls bei 0.0625 / 0.9375; die äussersten
    //   Linien (0/72) sind nur die Box-Kanten. Die Mediumslinien sollen auf die inneren treffen.
    // Zone so legen, dass diese Brüche exakt auf den Spuren (yTop/yBot) sitzen.
    private const double WrgInnerLineTopFrac = HvacSchemaSymbols.WrgAnschluss / HvacSchemaSymbols.WrgSeite; // 0.0625
    private const double WrgInnerLineBotFrac = 1.0 - WrgInnerLineTopFrac; // 0.9375

    private void UpdateWrgPlacement()
    {
        var leftEnd = _baseLimits[Medium.Aussenluft].XMax; // 600
        var rightStart = _baseLimits[Medium.Abluft].XMin;  // 810
        var yTop = _baseLimits[Medium.Aussenluft].YLine;   // 50  (Zuluft-Spur bei Tausch)
        var yBot = _baseLimits[Medium.Fortluft].YLine;     // 150 (Abluft-Spur bei Tausch)

        if (SelectedWrgTyp == WrgTyp.KVS)
        {
            // KVS: je ein Register auf der oberen (AUL/ZUL) und unteren (ABL/FOL) Spur.
            WrgWidth = KvsCoilHeight * KvsCoilAspect;      // 25
            WrgY = yTop - KvsCoilHeight / 2.0;            // 25
            WrgHeight = (yBot - yTop) + KvsCoilHeight;    // 150
        }
        else if (SelectedWrgTyp == WrgTyp.Plattentauscher)
        {
            // Platte (quadratisch): Höhe so, dass die Eck-Stutzen auf yTop/yBot fallen;
            // Breite = Höhe → Stutzen an den x-Zonenrändern = Track-Enden. So docken alle
            // vier Mediumslinien exakt an die Stutzen an.
            WrgHeight = (yBot - yTop) / (WrgInnerLineBotFrac - WrgInnerLineTopFrac); // 100 / 0.875 ≈ 114.3
            WrgWidth = WrgHeight;
            WrgY = yTop - WrgInnerLineTopFrac * WrgHeight;                          // ≈ 42.86
        }
        else // Rotor: hochkant. Die Mediumslinien sollen auf die INNEREN Grenzlinien
             // (ViewBox-y 4.5/67.5) treffen, nicht auf die äussersten Box-Kanten (0/72).
             // Daher Box höher legen und über yTop/yBot hinausragen lassen.
        {
            WrgHeight = (yBot - yTop) / (WrgInnerLineBotFrac - WrgInnerLineTopFrac); // 100 / 0.875 ≈ 114.3
            WrgWidth = WrgHeight * WrgRotorAspect;                                   // Aspekt beibehalten
            WrgY = yTop - WrgInnerLineTopFrac * WrgHeight;                           // ≈ 42.86
        }

        WrgX = Math.Round(leftEnd + (rightStart - leftEnd - WrgWidth) / 2.0);
    }

    private bool OverlapsWrgZone(double xLeft, double width, double gap)
    {
        // Wenn WRG aus ist oder die Werte noch nicht sauber sind -> keine Sperrzone
        if (!WrgEnabled || WrgWidth <= 0) return false;

        double wrgLeft = WrgX - gap;
        double wrgRight = WrgX + WrgWidth + gap;

        double left = xLeft;
        double right = xLeft + width;

        return right > wrgLeft && left < wrgRight;
    }

    /// <summary>So weit rückten die Spuren rechts des Geräts, als das Schema breiter wurde.</summary>
    private const double VersatzBreiteresSchema = 270;

    /// <summary>
    /// Projekte älterer Stände: Das Schema war schmaler, die Spuren rechts des Geräts (Zu- und
    /// Abluft) begannen weiter links. Mit den gespeicherten Lagen stünden ihre Apparate heute links
    /// der Wärmerückgewinnung, auf den Spuren von Aussen- und Fortluft.
    /// <para>
    /// Die Umrechnung gilt für beide Spuren gemeinsam, samt Raumanschlüssen: Reihenfolge und
    /// Umluft-Paare bleiben, wie sie sind, die Rechnung ändert sich nicht.
    /// </para>
    /// </summary>
    /// <param name="lagen">Linke Kante und Breite von allem, was auf den beiden Spuren steht.</param>
    /// <returns>Umrechnung alt → neu oder <c>null</c>, wenn die Lagen zum heutigen Schema passen.</returns>
    private Func<double, double>? UmrechnungAlterLagen(IReadOnlyCollection<(double Links, double Breite)> lagen)
    {
        var spur = _baseLimits[Medium.Zuluft];

        // Reine Zu- oder Abluftanlagen gibt es erst seit dem breiteren Schema. Heute lässt sich
        // nichts vor den Anfang der Spur schieben – was davor liegt, ist eine alte Lage.
        if (AnlagenArt != AnlagenArt.ZuUndAbluft || lagen.Count == 0 || lagen.Min(l => l.Links) >= spur.XMin)
            return null;

        double anfang = lagen.Min(l => l.Links);
        if (anfang + VersatzBreiteresSchema >= spur.XMin
            && lagen.Max(l => l.Links + l.Breite) + VersatzBreiteresSchema <= spur.XMax)
            return x => x + VersatzBreiteresSchema;

        // Alte und neue Lagen gemischt (altes Projekt, später ergänzt): auf die Spur zusammenrücken.
        var gap = Config.SchemaLayout.DeviceGap;
        double neuerAnfang = spur.XMin + gap;
        double platz = spur.XMax - gap - lagen.Max(l => l.Breite) - neuerAnfang;
        double spanne = lagen.Max(l => l.Links) - anfang;
        double mass = spanne > platz ? platz / spanne : 1.0;
        return x => Math.Round(neuerAnfang + (x - anfang) * mass);
    }

    /// <summary>
    /// Rechnet die Apparate alter Projekte auf das breitere Schema um und merkt sich die Umrechnung
    /// für die Raumanschlüsse, die erst danach geladen werden.
    /// </summary>
    private void RueckeAlteLagenNachRechts(IEnumerable<Persistence.RoomLinkDto>? raumanschluesse)
    {
        var apparate = Devices.Where(d => d.Medium is Medium.Zuluft or Medium.Abluft).ToList();
        var lagen = apparate.Select(d => (d.X, d.Width))
            .Concat((raumanschluesse ?? [])
                .Where(l => l.Medium is Medium.Zuluft or Medium.Abluft)
                .Select(l => (l.X, RoomLinkWidth)))
            .ToList();

        _umrechnungAlterLagen = UmrechnungAlterLagen(lagen);
        if (_umrechnungAlterLagen is not { } neu)
            return;

        foreach (var apparat in apparate)
            apparat.X = neu(apparat.X);
    }

    /// <summary>
    /// Projekte älterer Stände: Der Schalldämpfer hatte im Schema keine Grösse. Er war unsichtbar,
    /// und sein Platz wurde ohne Breite vergeben – er liegt deshalb auf dem Apparat links von ihm.
    /// Er bekommt den Platz rechts daneben; Apparate weiter rechts rücken nach, soweit nötig.
    /// <para>
    /// Die Reihenfolge in der Spur bleibt gleich, die Rechnung ändert sich also nicht. Reicht die
    /// Spur dafür nicht oder müsste ein Umluft-Paar auseinanderrücken, bleibt alles, wie es
    /// gespeichert ist.
    /// </para>
    /// </summary>
    private void EntzerreVerdeckteSchalldaempfer()
    {
        foreach (var spur in Devices.GroupBy(d => d.Medium).ToList())
        {
            var apparate = spur.OrderBy(d => d.X).ThenBy(d => d.Id).ToList();

            for (int i = 1; i < apparate.Count; i++)
            {
                var daempfer = apparate[i];
                if (daempfer.Typ != ApparatTyp.Schalldaempfer)
                    continue;

                var links = apparate[i - 1];
                if (daempfer.X >= links.X + links.Width)
                    continue; // liegt frei

                var neueLagen = PlaneNachruecken(spur.Key, apparate.Skip(i), links.X + links.Width);
                if (neueLagen is null)
                    continue;

                foreach (var (apparat, x) in neueLagen)
                    apparat.X = x;
            }
        }
    }

    /// <summary>
    /// Rechnet, wohin Apparate einer Spur rücken müssen, wenn links von ihnen bis
    /// <paramref name="rechteKante"/> belegt ist: der erste so weit nach rechts, dass der Abstand
    /// stimmt, die folgenden nur soweit nötig. Die Reihenfolge bleibt gleich – und damit die Rechnung.
    /// </summary>
    /// <param name="medium">Spur, deren Grenzen gelten.</param>
    /// <param name="apparate">Apparate rechts der belegten Stelle, von links nach rechts.</param>
    /// <param name="rechteKante">Rechte Kante dessen, was links von ihnen steht.</param>
    /// <returns>
    /// Die neuen Lagen (leer, wenn nichts rücken muss) oder <c>null</c>, wenn die Spur dafür nicht
    /// reicht oder ein Umluft-Paar auseinanderrücken müsste. Verschoben wird hier nichts.
    /// </returns>
    private List<(DeviceViewModel Apparat, double X)>? PlaneNachruecken(
        Medium medium, IEnumerable<DeviceViewModel> apparate, double rechteKante)
    {
        var gap = Config.SchemaLayout.DeviceGap;
        var wrgGap = Config.SchemaLayout.WrgGap;
        var lim = GetLimit(medium);
        var neueLagen = new List<(DeviceViewModel Apparat, double X)>();

        foreach (var apparat in apparate)
        {
            double x = Math.Max(apparat.X, rechteKante + gap);
            if (x <= apparat.X)
                break; // ab hier ist Platz

            bool umluftPaar = apparat.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff;
            if (umluftPaar
                || x + apparat.Width + gap > lim.XMax
                || OverlapsWrgZone(x, apparat.Width, wrgGap))
                return null;

            neueLagen.Add((apparat, x));
            rechteKante = x + apparat.Width;
        }

        return neueLagen;
    }

    /// <summary>
    /// Rechnet, welche Apparate einer Spur rücken müssen, damit an der Stelle <paramref name="x"/>
    /// ein Apparat der Breite <paramref name="breite"/> Platz hat. Was ganz links davon steht, bleibt.
    /// </summary>
    /// <returns>Die neuen Lagen oder <c>null</c>, wenn es nicht geht – siehe <see cref="PlaneNachruecken"/>.</returns>
    private List<(DeviceViewModel Apparat, double X)>? PlanePlatz(Medium medium, double x, double breite)
    {
        var lim = GetLimit(medium);
        if (x + breite + Config.SchemaLayout.DeviceGap > lim.XMax)
            return null;

        var betroffene = Devices
            .Where(d => d.Medium == medium && d.X + d.Width > x)
            .OrderBy(d => d.X).ThenBy(d => d.Id);

        return PlaneNachruecken(medium, betroffene, x + breite);
    }

    /// <summary>
    /// Macht einem Apparat Platz, der durch «Rückgängig» an seinen alten Ort zurückkommt, wenn dort
    /// inzwischen ein anderer steht. Was zum Gerät hin steht, bleibt; was aussen steht, rückt vom
    /// Gerät weg – nur soweit nötig und in derselben Reihenfolge. Reicht die Spur nicht oder müsste
    /// ein Umluft-Paar auseinanderrücken, bleibt alles stehen und lässt sich von Hand ordnen.
    /// </summary>
    private void SchaffePlatzFuerZurueckgeholten(DeviceViewModel apparat)
    {
        var nachbarn = Devices
            .Where(d => d.Medium == apparat.Medium && !ReferenceEquals(d, apparat))
            .ToList();
        if (!nachbarn.Any(d => d.X < apparat.X + apparat.Width && d.X + d.Width > apparat.X))
            return; // sein Platz ist frei

        var gap = Config.SchemaLayout.DeviceGap;
        var lim = GetLimit(apparat.Medium);
        double mitte = apparat.X + apparat.Width / 2;
        double linksVorher = Devices.Min(d => d.X);
        double rechtsVorher = Devices.Max(d => d.X + d.Width);

        double x = apparat.X;
        List<(DeviceViewModel Apparat, double X)>? neueLagen;
        if (IsUnitRightOf(apparat.Medium))
        {
            // Das Gerät liegt rechts: Wer rechts der Mitte steht, bleibt; die anderen rücken nach links.
            var innen = nachbarn.Where(d => d.X + d.Width / 2 > mitte).ToList();
            if (innen.Any(d => d.X < x + apparat.Width))
                x = innen.Min(d => d.X) - gap - apparat.Width;

            neueLagen = x < lim.XMin + gap ? null : new();
            double kante = x;
            foreach (var d in nachbarn.Except(innen).OrderByDescending(d => d.X).ThenByDescending(d => d.Id))
            {
                if (neueLagen is null)
                    break;

                double ziel = Math.Min(d.X, kante - gap - d.Width);
                if (ziel >= d.X)
                    break; // ab hier ist Platz

                bool raumanschlussImWeg = RoomLinks.Any(l => l.Medium == apparat.Medium
                    && l.X < d.X && l.X + RoomLinkWidth + gap > ziel);
                if (ziel < lim.XMin + gap || raumanschlussImWeg
                    || d.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff)
                {
                    neueLagen = null;
                    break;
                }

                neueLagen.Add((d, ziel));
                kante = ziel;
            }
        }
        else
        {
            // Das Gerät liegt links: Wer links der Mitte steht, bleibt; die anderen rücken nach rechts.
            var innen = nachbarn.Where(d => d.X + d.Width / 2 < mitte).ToList();
            if (innen.Any(d => d.X + d.Width > x))
                x = innen.Max(d => d.X + d.Width) + gap;

            bool passt = x == apparat.X
                || (x + apparat.Width + gap <= lim.XMax
                    && !OverlapsWrgZone(x, apparat.Width, Config.SchemaLayout.WrgGap));
            neueLagen = passt
                ? PlaneNachruecken(apparat.Medium,
                    nachbarn.Except(innen).OrderBy(d => d.X).ThenBy(d => d.Id), x + apparat.Width)
                : null;
        }

        bool umluftPaar = apparat.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff;
        if (neueLagen is null || (umluftPaar && x != apparat.X))
            return;

        apparat.X = x;
        foreach (var (nachbar, lage) in neueLagen)
            nachbar.X = lage;

        WeiteGeraetRahmenNachLinks(linksVorher);
        WeiteGeraetRahmenNachRechts(rechtsVorher);
        RebuildUmluftLinks();
    }

    /// <summary>
    /// Schafft auf einer Spur links des Geräts Platz am Gerät: Dort stehen die Apparate am rechten
    /// Ende der Spur, und neue kommen rechts dazu. Reicht der Platz nicht, rücken die vorhandenen
    /// nach links – nur soweit nötig und in derselben Reihenfolge, die Rechnung ändert sich also nicht.
    /// Ist die Spur voll oder steht ein Raumanschluss oder ein Umluft-Paar im Weg, bleibt alles stehen.
    /// </summary>
    private void SchaffePlatzAmGeraet(Medium medium, double breite)
    {
        if (!IsUnitRightOf(medium))
            return;

        var gap = Config.SchemaLayout.DeviceGap;
        var lim = GetLimit(medium);
        double grenze = lim.XMax - gap - breite - gap; // weiter rechts darf kein Apparat enden
        var neueLagen = new List<(DeviceViewModel Apparat, double X)>();

        foreach (var apparat in Devices.Where(d => d.Medium == medium)
                     .OrderByDescending(d => d.X).ThenByDescending(d => d.Id))
        {
            double x = grenze - apparat.Width;
            if (apparat.X <= x)
                break; // ab hier ist Platz

            bool raumanschlussImWeg = RoomLinks.Any(l => l.Medium == medium
                && l.X < apparat.X && l.X + RoomLinkWidth + gap > x);
            if (x < lim.XMin + gap || raumanschlussImWeg
                || apparat.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff)
                return;

            neueLagen.Add((apparat, x));
            grenze = x - gap;
        }

        foreach (var (apparat, x) in neueLagen)
            apparat.X = x;
    }

    /// <summary>
    /// Erster Platz einer Spur: gleich beim Gerät – links davon am rechten Ende der Spur, rechts
    /// davon am linken, aber nicht in der Zone der Wärmerückgewinnung.
    /// </summary>
    private double ErsterPlatz(Medium medium, double deviceWidth)
    {
        var gap = Config.SchemaLayout.DeviceGap;
        var wrgGap = Config.SchemaLayout.WrgGap;
        var lim = GetLimit(medium);

        double minX = lim.XMin + gap;
        double maxX = lim.XMax - deviceWidth - gap;

        double start = IsUnitRightOf(medium) ? maxX : minX;
        if (OverlapsWrgZone(start, deviceWidth, wrgGap))
            start = WrgX + WrgWidth + wrgGap;

        return Math.Clamp(start, minX, maxX);
    }

    /// <summary>
    /// Nächster freier Platz in der Spur eines Mediums für einen Apparat der Breite
    /// <paramref name="deviceWidth"/>: rechts neben dem Apparat, der am weitesten rechts endet,
    /// sonst in der ersten Lücke, in die er samt Abstand passt.
    /// <para>
    /// Massgebend ist die rechte Kante der vorhandenen Apparate (Lage plus Breite). Früher zählte
    /// die Breite des neuen Apparats ab der linken Kante des letzten – ein schmaler Apparat landete
    /// so auf einem breiten davor.
    /// </para>
    /// </summary>
    private double GetNextXFor(Medium medium, double deviceWidth = 70)
    {
        var gap = Config.SchemaLayout.DeviceGap;
        var wrgGap = Config.SchemaLayout.WrgGap;
        var lim = GetLimit(medium);

        // Track-Grenzen so, dass der Apparat komplett sichtbar bleibt
        double minX = lim.XMin + gap;
        double maxX = lim.XMax - deviceWidth - gap;

        // WRG-Sperrzone (nur wenn WRG aktiv)
        double wrgRightStart = WrgX + WrgWidth + wrgGap;

        // belegte Abschnitte dieser Spur: linke und rechte Kante je Apparat
        var belegt = Devices
            .Where(d => d.Medium == medium)
            .Select(d => (Links: d.X, Rechts: d.X + Math.Max(0.0, d.Width)))
            .OrderBy(b => b.Links)
            .ToList();

        // 1) Wenn noch keine Geräte: starte am Gerät, aber nicht in WRG-Zone
        if (belegt.Count == 0)
            return ErsterPlatz(medium, deviceWidth);

        // 2) Kandidat: rechts neben dem Apparat, der am weitesten rechts endet
        double xCandidate = belegt.Max(b => b.Rechts) + gap;

        // Falls Kandidat in WRG-Zone landet -> hinter WRG springen
        if (OverlapsWrgZone(xCandidate, deviceWidth, wrgGap))
            xCandidate = wrgRightStart;

        if (xCandidate <= maxX)
            return Math.Clamp(xCandidate, minX, maxX);

        // 3) Sonst: erste Lücke suchen, in die der Apparat samt Abstand passt (WRG-Zone überspringen)
        double cursor = minX;

        foreach (var b in belegt)
        {
            // Cursor darf nicht in WRG-Zone liegen
            if (OverlapsWrgZone(cursor, deviceWidth, wrgGap))
                cursor = wrgRightStart;

            // Apparate, die ganz links vom Cursor enden, sind schon berücksichtigt
            if (b.Rechts + gap <= cursor)
                continue;

            if (b.Links - cursor >= deviceWidth + gap)
                return Math.Clamp(cursor, minX, maxX);

            cursor = Math.Max(cursor, b.Rechts + gap);
        }

        // Cursor am Ende ebenfalls WRG-frei machen
        if (OverlapsWrgZone(cursor, deviceWidth, wrgGap))
            cursor = wrgRightStart;

        return Math.Clamp(cursor, minX, maxX);
    }
}
