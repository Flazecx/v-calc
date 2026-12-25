using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    /// <summary>Controls which layers (schema / IO) are visible in the canvas.</summary>
    [ObservableProperty] private SchemaDisplayMode displayMode = SchemaDisplayMode.SchemaOnly;

    /// <summary>True when the IO-points layer should be visible.</summary>
    public bool ShowIoLayer => DisplayMode != SchemaDisplayMode.SchemaOnly;

    /// <summary>True when the schema/apparatus layer should be visible.</summary>
    public bool ShowSchemaLayer => DisplayMode != SchemaDisplayMode.IoOnly;

    // Bindable mode selectors (used by the layer-mode RadioButtons in the toolbar).
    // Setting a property to true switches the active mode; setting to false is a no-op.

    /// <summary>
    /// Gets or sets whether the "Schema only" mode is active.
    /// Binding this to a RadioButton's <c>IsChecked</c> switches to <see cref="SchemaDisplayMode.SchemaOnly"/>.
    /// </summary>
    public bool IsSchemaOnlyMode
    {
        get => DisplayMode == SchemaDisplayMode.SchemaOnly;
        set { if (value) DisplayMode = SchemaDisplayMode.SchemaOnly; }
    }

    /// <summary>
    /// Gets or sets whether the "IO only" mode is active.
    /// Binding this to a RadioButton's <c>IsChecked</c> switches to <see cref="SchemaDisplayMode.IoOnly"/>.
    /// </summary>
    public bool IsIoOnlyMode
    {
        get => DisplayMode == SchemaDisplayMode.IoOnly;
        set { if (value) DisplayMode = SchemaDisplayMode.IoOnly; }
    }

    /// <summary>
    /// Gets or sets whether the "Schema + IO" mode is active.
    /// Binding this to a RadioButton's <c>IsChecked</c> switches to <see cref="SchemaDisplayMode.SchemaAndIo"/>.
    /// </summary>
    public bool IsSchemaAndIoMode
    {
        get => DisplayMode == SchemaDisplayMode.SchemaAndIo;
        set { if (value) DisplayMode = SchemaDisplayMode.SchemaAndIo; }
    }

    partial void OnDisplayModeChanged(SchemaDisplayMode value)
    {
        OnPropertyChanged(nameof(ShowIoLayer));
        OnPropertyChanged(nameof(ShowSchemaLayer));
        OnPropertyChanged(nameof(IsSchemaOnlyMode));
        OnPropertyChanged(nameof(IsIoOnlyMode));
        OnPropertyChanged(nameof(IsSchemaAndIoMode));
        IoPointsCanvasView?.Refresh();
    }

    /// <summary>All IO points placed in the schema.</summary>
    public ObservableCollection<IoPointViewModel> IoPoints { get; } = new();

    /// <summary>Filtered view of IO points, visible only when <see cref="ShowIoLayer"/> is true.</summary>
    public ICollectionView IoPointsCanvasView { get; private set; } = null!;

    private void InitIoPointsView()
    {
        IoPointsCanvasView = CollectionViewSource.GetDefaultView(IoPoints);
        // Allgemeine Schaltschrank-Funktionen (Freigabe/Betriebsmeldung/Störung/FU) erscheinen NICHT
        // als Feld-IO auf dem Schema-Canvas — nur in der IO-Liste + im DXF-Schaltschrank.
        IoPointsCanvasView.Filter = o => ShowIoLayer && o is IoPointViewModel p && !p.IsSchaltschrankFunktion;
    }

    /// <summary>
    /// Adds a new IO point attached to the given device with the specified type and placement.
    /// Sensors are forced to BeforeDevice/AfterDevice for track-line positioning.
    /// </summary>
    public IoPointViewModel AddIoPoint(int deviceId, IoPointType type, IoPlacement placement, string name = "")
    {
        var device = Devices.FirstOrDefault(d => d.Id == deviceId);

        // Sensors belong on the duct line → redirect Above/Below/OnDevice to AfterDevice
        if (IoPointViewModel.IsSensorType(type)
            && placement is IoPlacement.Above or IoPlacement.Below or IoPlacement.OnDevice)
        {
            placement = IoPlacement.AfterDevice;
        }

        var vm = new IoPointViewModel
        {
            Type = type,
            Placement = placement,
            AttachedDeviceId = deviceId,
            Name = string.IsNullOrWhiteSpace(name) ? IoPointViewModel.GetSymbol(type) : name,
        };

        IoPoints.Add(vm);

        if (vm.IsDuctSensor)
            RebuildSensorPositions();          // Luftzustands-Fühler: geräteunabhängig auf der Spur
        else if (device != null)
            RebuildIoPointPositionsForDevice(device);

        return vm;
    }

    /// <summary>Removes an IO point from the schema.
    /// Rule 2: If the IO point is linked to a logical <see cref="IoEntry"/>, that entry is
    /// marked as <see cref="IoEntry.IsDeactivated"/> rather than deleted.
    /// </summary>
    public void RemoveIoPoint(IoPointViewModel point)
    {
        // Rule 2: IoPoint deleted → linked IoEntry stays but is marked deactivated.
        if (point.IoEntryReferenceId.HasValue)
        {
            var linkedEntry = IoList.FirstOrDefault(e => e.Id == point.IoEntryReferenceId.Value);
            if (linkedEntry != null)
            {
                linkedEntry.IsDeactivated = true;
                // Use the stable SourceKey so the deactivated state is correctly re-applied
                // after re-generation even when the displayed Tag has been overridden.
                _deactivatedIoEntryTags.Add(linkedEntry.SourceKey ?? linkedEntry.Tag);
            }
        }

        IoPoints.Remove(point);

        if (point.AttachedDeviceId.HasValue)
        {
            var device = Devices.FirstOrDefault(d => d.Id == point.AttachedDeviceId.Value);
            if (device != null)
                RebuildIoPointPositionsForDevice(device);
        }
    }

    // Mindestabstand zwischen zwei IO-Symbolen beim Auto-Entzerren.
    private const double IoOverlapGap = 4.0;

    /// <summary>
    /// Recomputes canvas positions for all IO points attached to the given device, then runs the
    /// overlap-resolution pass. Sensors sit on the duct line directly at their own device (no more
    /// global spread across the medium); functions/actuators stack above/below the device.
    /// Sensors and functions are stacked in independent groups so their indices don't interfere.
    /// </summary>
    internal void RebuildIoPointPositionsForDevice(DeviceViewModel device)
    {
        PlaceIoPointsOfDevice(device);
        ResolveIoOverlaps();
        PlatziereWasserfuehler(); // sitzt am Erhitzer und weicht dessen Nachbarn aus

        // Regelkreis-Linien folgen den (neu positionierten) IO-Punkten.
        if (ShowRegelkreise) UpdateRegelkreisGeometry();
    }

    /// <summary>Legt die Punkte eines Apparats auf ihre Plätze, ohne Rücksicht auf andere Apparate.</summary>
    private void PlaceIoPointsOfDevice(DeviceViewModel device)
    {
        // Am Apparat bleiben: Aktoren/Funktionen (Motoren) UND gerätebezogene Wächter
        // (Differenzdruck/Drehzahl/Strömung am Filter/Ventilator/Rotor). Nur die Luftzustands-
        // Fühler (IsDuctSensor) liegen geräteunabhängig ausserhalb des Geräts → RebuildSensorPositions.
        // Gezeichnete Punkte zuerst: Schaltschrank-Funktionen erscheinen nicht im Schema und dürfen
        // den sichtbaren keinen Platz im Stapel wegnehmen. Sonst gilt die Reihenfolge der Liste.
        var attached = IoPoints
            .Where(p => p.AttachedDeviceId == device.Id && !p.IsDuctSensor)
            .OrderBy(p => p.IsSchaltschrankFunktion)
            .ToList();
        bool mitDruckwaechter = attached.Any(p => IsSpanningPressureSwitch(p, device));

        // Unterster gezeichneter Punkt direkt über dem Apparat (z. B. der Revisionsschalter): Er
        // sitzt zwischen Apparat und Δp-Wächter, alle weiteren kommen über den Δp-Wächter.
        IoPointViewModel? unterster = null;

        foreach (var grp in attached.GroupBy(p => p.Placement))
        {
            int idx = 0;
            foreach (var point in grp.Where(p => !IsSpanningPressureSwitch(p, device)))
            {
                point.SetSpanning(false);

                // Von Hand verschoben: Der Versatz gilt ab dem ersten Platz (siehe ApplyIoPointDrag).
                if (point.HasManualPosition)
                {
                    point.UpdatePosition(device, 0);
                    continue;
                }

                bool ueberDruckwaechter = mitDruckwaechter && grp.Key == IoPlacement.Above && idx > 0;
                point.UpdatePosition(device, idx, ueberDruckwaechter ? SpannKasten + 2 * SpanGap : 0);
                if (idx == 0 && grp.Key == IoPlacement.Above && !point.IsSchaltschrankFunktion)
                    unterster = point;
                idx++;
            }
        }

        foreach (var point in attached.Where(p => IsSpanningPressureSwitch(p, device)))
            PlaceSpanningPressureSwitch(point, device, unterster);

        if (device.Typ == ApparatTyp.Mischbox)
            RichteAntriebeDerMischboxAus(device, attached);
    }

    /// <summary>
    /// Die Antriebe der Mischbox stehen über ihrer linken Klappe statt über der Mitte. So bleibt
    /// die Seite frei, an der die Umluft eintritt (siehe <see cref="RebuildUmluftLinks"/>), auch
    /// wenn die Abluft über der Zuluft liegt. Von Hand verschobene Punkte bleiben, wo sie sind.
    /// </summary>
    private void RichteAntriebeDerMischboxAus(DeviceViewModel mischbox, IEnumerable<IoPointViewModel> punkte)
    {
        const double streifen = Services.Schema.HvacSchemaSymbols.MischboxStreifen;
        var kasten = MischboxKasten(mischbox);
        double x = kasten.Left + kasten.Width * (mischbox.IsFlowReversed ? 1 - streifen / 2 : streifen / 2);

        // Tritt die Umluft von oben ein, ist die Ecke über der linken Klappe offen: Die Wirklinie
        // reicht dann bis zur Klappe hinunter.
        double ziel = UmluftVonUnten ? kasten.Top : kasten.Top + kasten.Height * streifen;

        foreach (var punkt in punkte.Where(p => p.Placement == IoPlacement.Above
                     && !p.HasManualPosition && !p.IsSchaltschrankFunktion && !p.IsSpanning))
            punkt.RichteWirklinieAus(x, ziel);
    }

    // Gespreizter Δp-Wächter: Überstand der Schenkel je Apparatseite (klein → Schenkel liegen nah an
    // der Apparatkante, weniger Überlappung mit Nachbar-Bügeln) + Höhe Kasten→Spur über der halben
    // Apparathöhe. Benachbarte Bügel werden um SpanStagger höhenversetzt, damit sich Kästen/Schenkel
    // nicht überlagern.
    internal const double SpanOverhang = 9.0;
    internal const double SpanHeightAboveTrack = 34.0;
    internal const double SpanStagger = 18.0;
    private const double SpanGap = 2.0; // Luft zwischen Δp-Kasten und Punkt darunter
    private const double SpannKasten = Services.Schema.HvacSchemaSymbols.SpannKastenMax;

    /// <summary>
    /// Ein Differenzdruckwächter an einem Ventilator oder Filter wird fix ÜBER dem Apparat platziert
    /// und spannt mit zwei Schenkeln UM ihn herum (∏). Andere Δp-Wächter (z. B. am Rotor) bleiben am Apparat.
    /// </summary>
    private static bool IsSpanningPressureSwitch(IoPointViewModel p, DeviceViewModel d)
        => p.Type == IoPointType.DifferentialPressureSwitch
           && d.Typ is ApparatTyp.Ventilator or ApparatTyp.Filter;

    /// <summary>
    /// Platziert den gespreizten Δp-Wächter mittig ÜBER dem Apparat: Footprint-Breite = Apparatbreite
    /// + Überstand je Seite (Schenkel reichen knapp neben den Apparat), Höhe vom Kasten oben bis auf
    /// die Spurlinie. Folgt dem Apparat; manueller Offset bleibt erhalten. Connector entfällt (die
    /// Schenkel sind der Abgriff).
    /// </summary>
    /// <param name="darunter">Punkt zwischen Apparat und Δp-Wächter; der Kasten sitzt über ihm.</param>
    private void PlaceSpanningPressureSwitch(
        IoPointViewModel point, DeviceViewModel device, IoPointViewModel? darunter = null)
    {
        double trackY = device.Y + device.Height / 2.0;

        // Benachbarte Δp-Bügel auf derselben Spur höhenversetzt stapeln (jeder zweite höher), damit
        // sich Kästen und Schenkel nebeneinanderliegender Apparate nicht überlagern.
        var sameTrack = Devices
            .Where(d => d.Typ is ApparatTyp.Ventilator or ApparatTyp.Filter
                        && Math.Abs((d.Y + d.Height / 2.0) - trackY) < 1.0)
            .OrderBy(d => d.X)
            .ToList();
        // Nachbar ist nur, wessen Bügel den eigenen berührt – nicht der Filter am anderen Ende der Spur.
        int idx = 0;
        for (int i = sameTrack.FindIndex(d => d.Id == device.Id);
             i > 0 && sameTrack[i].X - (sameTrack[i - 1].X + sameTrack[i - 1].Width) < 2 * SpanOverhang;
             i--)
            idx++;
        double extra = idx % 2 == 1 ? SpanStagger : 0.0;

        double w = device.Width + 2 * SpanOverhang;
        double h = device.Height / 2.0 + SpanHeightAboveTrack;
        if (darunter is not null)
            h = Math.Max(h, trackY - darunter.CanvasTop + SpanGap + SpannKasten);
        h += extra;

        // Untere Spur: Der Kasten bleibt unter den Apparaten der oberen Spur, soweit der Platz reicht.
        double mitte = device.X + device.Width / 2.0;
        double obenFrei = Devices
            .Where(d => d.Y + d.Height < trackY
                        && d.X < mitte + SpannKasten / 2.0 && d.X + d.Width > mitte - SpannKasten / 2.0)
            .Select(d => d.Y + d.Height + 1.0)
            .DefaultIfEmpty(double.NegativeInfinity)
            .Max();
        double tiefste = (darunter?.CanvasTop - SpanGap ?? device.Y) - SpannKasten;
        if (trackY - h < obenFrei)
            h = trackY - Math.Max(trackY - h, Math.Min(obenFrei, tiefste));

        point.SetSpanning(true, w, h);

        double left = device.X - SpanOverhang;
        double top = trackY - h;

        if (point.HasManualPosition)
        {
            left += point.ManualOffsetX;
            top += point.ManualOffsetY;
        }

        point.CanvasLeft = left;
        point.CanvasTop = top;
        point.ClearConnector();
    }

    // Mindestabstand zwischen Apparate-Gehäuse-Kante und Fühler bzw. zwischen gestapelten Fühlern.
    private const double SensorDuctMargin = 20.0;
    private const double SensorDuctSpacing = IoPointViewModel.SensorDiameter + 10.0;
    private const double SensorDuctMinSpacing = IoPointViewModel.SensorDiameter + 2.0; // enger nie

    /// <summary>
    /// Positioniert ALLE Fühler (Mess-/Wächter-Typen) auf ihrer Medien-Spur, AUSSERHALB des
    /// Gerät-Gehäuses (Housing) auf der Seite, auf der ihr Kanal liegt, je Spur gestapelt.
    /// Unabhängig von der Apparat-Position (folgt dem Apparat NICHT). Gerätelose Fühler (z. B.
    /// Frostschutzthermostat) haben ihren festen Luftweg (<see cref="LuftwegDesFuehlers"/>).
    /// Vom Gerät weg gilt die Reihenfolge der I/O-Liste; von Hand angefügte Symbole folgen danach.
    /// </summary>
    internal void RebuildSensorPositions()
    {
        var amErhitzer = PlatziereWasserfuehler();
        var sensors = IoPoints.Where(p => p.IsDuctSensor && p != amErhitzer).ToList();
        if (sensors.Count == 0) return;

        // Gehäuse-Kanten; ohne Housing Fallback auf die WRG-Zone bzw. die Canvas-Mitte.
        bool hasHousing = GeraetWidth > 0;
        double hLeft  = hasHousing ? GeraetX : (WrgEnabled && WrgWidth > 0 ? WrgX : 600);
        double hRight = hasHousing ? GeraetX + GeraetWidth : (WrgEnabled && WrgWidth > 0 ? WrgX + WrgWidth : 700);

        const double d = IoPointViewModel.SensorDiameter;

        var liste = IoList.Select((e, i) => (e.Id, i)).ToLookup(x => x.Id, x => x.i);
        int PlatzInDerListe(IoPointViewModel p)
            => p.IoEntryReferenceId is { } id && liste.Contains(id) ? liste[id].First() : int.MaxValue;

        (bool Left, double TrackY) KeyFor(IoPointViewModel p)
        {
            var medium = LuftwegDesFuehlers(p);
            bool left = IsUnitRightOf(medium);
            double trackY = GetLimit(medium).YLine;
            return (left, trackY);
        }

        foreach (var grp in sensors.GroupBy(KeyFor))
        {
            bool left = grp.Key.Left;
            double trackY = grp.Key.TrackY;
            var reihe = grp.OrderBy(PlatzInDerListe).ThenBy(x => x.Name, StringComparer.Ordinal).ThenBy(x => x.Id).ToList();

            // Reicht das Blatt nicht für die ganze Reihe, rücken die Fühler zusammen – höchstens
            // bis sie sich fast berühren. Erst danach stehen die letzten am Blattrand aufeinander.
            double erster = left ? hLeft - SensorDuctMargin : hRight + SensorDuctMargin;
            double platz = left ? erster - d : 1300 - d - erster;
            double abstand = reihe.Count > 1
                ? Math.Clamp(platz / (reihe.Count - 1), SensorDuctMinSpacing, SensorDuctSpacing)
                : SensorDuctSpacing;

            for (int idx = 0; idx < reihe.Count; idx++)
            {
                double cx = erster + (left ? -idx : idx) * abstand;
                reihe[idx].PlaceOnDuct(Math.Clamp(cx, d, 1300 - d), trackY);
            }
        }

        if (ShowRegelkreise) UpdateRegelkreisGeometry();
    }

    /// <summary>
    /// Wasserseitiger Frostschutzfühler: Er misst den Rücklauf des Lufterhitzers, nicht die Luft,
    /// und sitzt darum am ersten Lufterhitzer in Luftrichtung statt im Zuluftkanal – auf der
    /// Seite, die frei ist: unter dem Erhitzer, oder darüber neben dem Ventilantrieb, wenn
    /// darunter ein anderer Luftweg liegt. Die I/O-Liste führt ihn nur mit einem Lufterhitzer, der
    /// Wasser oder Dampf führt. Ein von Hand angelegter Fühler ohne Lufterhitzer – oder einer, der
    /// einem Apparat zugeordnet ist – bleibt ein Kanalfühler.
    /// </summary>
    /// <returns>Der gesetzte Fühler oder <c>null</c>.</returns>
    private const double WasserfuehlerEinzug = 3.0; // Stiel so weit innerhalb der linken Erhitzerkante
    private const double WasserfuehlerBereich = 80.0; // so weit über dem Erhitzer zählen Symbole als im Weg
    private const double WasserfuehlerLuft = 2.0;   // Luft zwischen Fühlerkopf und Symbol darunter

    private IoPointViewModel? PlatziereWasserfuehler()
    {
        var fuehler = IoPoints.FirstOrDefault(p => !p.AttachedDeviceId.HasValue
            && p.Type == IoPointType.TemperatureSensor
            && Kennung(p) == IoListGenerator.FrostwaechterWasser);
        if (fuehler is null) return null;

        var erhitzer = new[] { Medium.Aussenluft, Medium.Zuluft }
            .SelectMany(DevicesInFlowOrder)
            .FirstOrDefault(d => d.Typ == ApparatTyp.Lufterhitzer);
        if (erhitzer is null) return null;

        double spur = GetLimit(erhitzer.Medium).YLine;
        bool untersteSpur = !Enum.GetValues<Medium>().Any(m => HasMedium(m) && GetLimit(m).YLine > spur + 0.5);
        if (untersteSpur)
        {
            fuehler.PlaceAtDevice(erhitzer.X + erhitzer.Width / 2.0, erhitzer.Y + erhitzer.Height, unten: true);
            return fuehler;
        }

        // Über dem Erhitzer steht sein Ventilantrieb: Der Stiel läuft links daran vorbei (rechts
        // steht dessen Beschriftung), der Kopf liegt über allem, was dort gezeichnet ist.
        double x = erhitzer.X + WasserfuehlerEinzug;
        double halb = IoPointViewModel.SensorDiameter / 2.0;
        var darueber = IoPoints
            .Where(p => p != fuehler && !p.IsSchaltschrankFunktion
                        && p.CanvasLeft < x + halb && p.CanvasLeft + p.RenderWidth > x - halb
                        && p.CanvasTop < erhitzer.Y && p.CanvasTop + p.RenderHeight > erhitzer.Y - WasserfuehlerBereich)
            .Select(p => (double?)p.CanvasTop)
            .Min();
        fuehler.PlaceAtDevice(x, erhitzer.Y, unten: false, kopfUeber: darueber - WasserfuehlerLuft);
        return fuehler;
    }

    /// <summary>
    /// Nudges auto-positioned IO symbols apart so they don't overlap. Manually positioned points
    /// (<see cref="IoPointViewModel.HasManualPosition"/>) are left untouched and ignored as
    /// obstacles. Works per horizontal "lane" (points sharing a rounded vertical level), pushing
    /// later points to the right — vertical stacks are preserved because their rows live in
    /// different lanes.
    /// </summary>
    private void ResolveIoOverlaps()
    {
        const double canvasWidth = 1300.0;

        // Luftzustands-Fühler werden separat (RebuildSensorPositions) gestapelt → hier ausnehmen.
        // Gespreizte Δp-Wächter sitzen fix über dem Apparat → nicht entzerren.
        var autoPoints = IoPoints
            .Where(p => !p.HasManualPosition && p.AttachedDeviceId.HasValue && !p.IsDuctSensor && !p.IsSpanning
                        && !p.IsSchaltschrankFunktion) // nicht gezeichnet → kein Hindernis
            .ToList();
        if (autoPoints.Count < 2) return;

        foreach (var lane in autoPoints.GroupBy(p => Math.Round(p.CanvasTop)))
        {
            var ordered = lane.OrderBy(p => p.CanvasLeft).ThenBy(p => p.Id).ToList();
            double cursorRight = double.NegativeInfinity;

            foreach (var point in ordered)
            {
                double w = point.RenderWidth;

                if (point.CanvasLeft < cursorRight + IoOverlapGap)
                {
                    double pushed = Math.Min(cursorRight + IoOverlapGap, canvasWidth - w);
                    if (pushed > point.CanvasLeft)
                    {
                        point.CanvasLeft = pushed;
                        var dev = Devices.FirstOrDefault(d => d.Id == point.AttachedDeviceId!.Value);
                        if (dev != null) point.UpdateConnector(dev);
                    }
                }

                cursorRight = point.CanvasLeft + w;
            }
        }
    }

    /// <summary>
    /// Applies an interactive drag to an IO point: marks it as manually positioned and accumulates
    /// the delta into its offset (relative to the auto anchor, so it still follows the device).
    /// Mirrors <see cref="ApplyDrag"/> for devices. The resulting canvas position is clamped to the
    /// canvas bounds.
    /// </summary>
    public void ApplyIoPointDrag(IoPointViewModel point, double dx, double dy)
    {
        const double canvasWidth = 1300.0;
        const double canvasHeight = 200.0;

        var device = point.AttachedDeviceId.HasValue
            ? Devices.FirstOrDefault(d => d.Id == point.AttachedDeviceId.Value)
            : null;

        bool ersterZug = !point.HasManualPosition;
        point.HasManualPosition = true;

        double w = point.RenderWidth;
        double h = point.RenderHeight;

        if (point.IsDuctSensor)
        {
            // Luftzustands-Fühler: Offset relativ zum Spur-Anker (RebuildSensorPositions wendet ihn an).
            point.ManualOffsetX += dx;
            point.ManualOffsetY += dy;
            RebuildSensorPositions();

            // Der Fühler am Erhitzer darf in den Freiraum über und unter dem Schema.
            double oben = point.AmApparat ? -SchemaTopPad : 0;
            double unten = point.AmApparat ? SchemaBandHeight + SchemaBottomPad : canvasHeight;
            double cl = Math.Clamp(point.CanvasLeft, 0, canvasWidth - w);
            double ct = Math.Clamp(point.CanvasTop,  oben, unten - h);
            point.ManualOffsetX += cl - point.CanvasLeft;
            point.ManualOffsetY += ct - point.CanvasTop;
            RebuildSensorPositions();
        }
        else if (device != null)
        {
            if (ersterZug && !point.IsSpanning)
            {
                // Der Punkt bleibt beim ersten Ziehen, wo er steht – auch aus dem Stapel heraus
                // oder von einem seitlich versetzten Platz (Antriebe der Mischbox).
                double links = point.CanvasLeft, oben = point.CanvasTop;
                point.ManualOffsetX = point.ManualOffsetY = 0;
                point.UpdatePosition(device, 0);
                point.ManualOffsetX = links - point.CanvasLeft;
                point.ManualOffsetY = oben - point.CanvasTop;
            }

            point.ManualOffsetX += dx;
            point.ManualOffsetY += dy;
            point.UpdatePosition(device, 0);

            // Re-clamp the offset so the symbol stays fully on the canvas. Über und unter dem
            // Schema ist Freiraum; dort stehen die Punkte der Apparate auf der oberen Spur.
            double clampedLeft = Math.Clamp(point.CanvasLeft, 0, canvasWidth - w);
            double clampedTop  = Math.Clamp(point.CanvasTop,  -SchemaTopPad, SchemaBandHeight + SchemaBottomPad - h);
            point.ManualOffsetX += clampedLeft - point.CanvasLeft;
            point.ManualOffsetY += clampedTop  - point.CanvasTop;
            point.UpdatePosition(device, 0);
        }
        else
        {
            // Geräteloser ("genereller") IO-Punkt: kein Anker → CanvasLeft/Top direkt bewegen.
            // Die absolute Position wird (für Persistenz + Re-Layout) in ManualOffsetX/Y gespiegelt.
            double left = Math.Clamp(point.CanvasLeft + dx, 0, canvasWidth - w);
            double top  = Math.Clamp(point.CanvasTop  + dy, 0, canvasHeight - h);
            point.CanvasLeft = left;
            point.CanvasTop  = top;
            point.ManualOffsetX = left;
            point.ManualOffsetY = top;
            RebuildUnattachedIoPointPositions(); // Anschlusslinie zur Wärmerückgewinnung nachführen
        }

        // Regelkreis-Linien folgen dem gezogenen IO-Punkt live.
        if (ShowRegelkreise) UpdateRegelkreisGeometry();
    }

    /// <summary>
    /// Resets an IO point back to automatic placement, discarding any manual drag offset.
    /// </summary>
    public void ResetIoPointPosition(IoPointViewModel point)
    {
        point.HasManualPosition = false;
        point.ManualOffsetX = 0;
        point.ManualOffsetY = 0;

        if (point.IsDuctSensor)
        {
            RebuildSensorPositions();
        }
        else if (point.AttachedDeviceId.HasValue)
        {
            var device = Devices.FirstOrDefault(d => d.Id == point.AttachedDeviceId.Value);
            if (device != null)
                RebuildIoPointPositionsForDevice(device);
        }
        else
        {
            RebuildUnattachedIoPointPositions();
        }
    }

    /// <summary>
    /// Recomputes canvas positions for all IO points in the schema.
    /// Call this after loading a project or any bulk device position change.
    /// </summary>
    internal void RebuildAllIoPointPositions()
    {
        // Erst alle Punkte setzen, dann entzerren: Wechseln die Apparate die Spur (andere Bauart der
        // Wärmerückgewinnung), wichen sie sonst Punkten aus, die gleich selbst noch wegrücken.
        foreach (var device in Devices)
            PlaceIoPointsOfDevice(device);
        ResolveIoOverlaps();

        RebuildSensorPositions();
        RebuildUnattachedIoPointPositions();

        if (ShowRegelkreise) UpdateRegelkreisGeometry();
    }

    /// <summary>
    /// Luftweg, in dem ein Fühler misst: der seines Apparats. Gerätelose Fühler gehören auf die
    /// Zuluft – ausser der Luftqualität (was der Raum braucht, zeigt die Abluft) und der
    /// Fortlufttemperatur nach der Wärmerückgewinnung.
    /// </summary>
    private Medium LuftwegDesFuehlers(IoPointViewModel p)
    {
        if (p.AttachedDeviceId is { } id && Devices.FirstOrDefault(d => d.Id == id) is { } apparat)
            return apparat.Medium;

        if (AnlagenArt != AnlagenArt.ZuUndAbluft)
            return AnlagenArt == AnlagenArt.NurAbluft ? Medium.Abluft : Medium.Zuluft;

        if (Kennung(p) == IoListGenerator.FortluftfuehlerWrg) return Medium.Fortluft;
        return p.Type == IoPointType.AirQualitySensor ? Medium.Abluft : Medium.Zuluft;
    }

    /// <summary>Kennung des Datenpunkts, wie sie erzeugt wurde – auch wenn der Anwender sie überschrieben hat.</summary>
    private string Kennung(IoPointViewModel p)
        => IoList.FirstOrDefault(e => e.Id == p.IoEntryReferenceId)?.SourceKey ?? p.Name;

    /// <summary>Datenpunkt der Wärmerückgewinnung? Massgebend ist die Kennung, wie sie erzeugt wurde.</summary>
    private bool IsWrgPoint(IoPointViewModel p)
    {
        if (p.AttachedDeviceId.HasValue || p.IsDuctSensor || !WrgEnabled || WrgWidth <= 0) return false;

        var kennung = Kennung(p);
        return kennung.StartsWith("A-WRG-", StringComparison.Ordinal)
               || kennung.StartsWith("B-WRG-", StringComparison.Ordinal);
    }

    /// <summary>Antrieb der Wärmerückgewinnung (Bypassklappe, Rotor, Regelventil), falls vorhanden.</summary>
    private IoPointViewModel? WrgActuator()
        => IoPoints.FirstOrDefault(p => IsWrgPoint(p) && !p.IsSensor && !p.IsSchaltschrankFunktion);

    private const double WrgActuatorGap = 3.0; // Luft zwischen Wirklinie und Wärmerückgewinnung

    /// <summary>
    /// Setzt die gezeichneten Punkte der Wärmerückgewinnung an ihren Ort und liefert sie zurück:
    /// <list type="bullet">
    ///   <item>Bypassklappe und Rotorantrieb stehen auf der Wärmerückgewinnung.</item>
    ///   <item>Das Regelventil des Kreislaufverbundsystems steht am Zwischenkreis.</item>
    ///   <item>Der Differenzdruck misst die Abluftseite des Plattenwärmetauschers: rechts an der
    ///   eintretenden Abluft (obere Spur), links an der austretenden Fortluft (untere Spur).</item>
    /// </list>
    /// </summary>
    private HashSet<IoPointViewModel> PlaceWrgPoints()
    {
        var gesetzt = new HashSet<IoPointViewModel>();
        double mitte = WrgX + WrgWidth / 2.0;
        double oberkante = WrgY - WrgActuatorGap; // bis hier ist über der Wärmerückgewinnung belegt

        if (WrgActuator() is { } antrieb)
        {
            antrieb.SetSpanning(false);
            if (SelectedWrgTyp == WrgTyp.KVS)
            {
                double hoehe = WrgY + WrgHeight / 2.0;
                antrieb.PlaceActuator(WrgXRight + antrieb.RenderWidth / 2.0 + WrgActuatorGap, hoehe,
                    new System.Windows.Point(mitte + KvsRohrAbstand, hoehe));
            }
            else
            {
                antrieb.PlaceActuator(mitte, oberkante, new System.Windows.Point(mitte, WrgY));
                if (!antrieb.HasManualPosition) oberkante = antrieb.CanvasTop - SpanGap;
            }
            gesetzt.Add(antrieb);
        }

        var druck = IoPoints.FirstOrDefault(p => IsWrgPoint(p)
            && p.Type is IoPointType.DifferentialPressureSensor or IoPointType.DifferentialPressureSwitch);
        if (druck is { HasManualPosition: false } && SelectedWrgTyp == WrgTyp.Plattentauscher)
        {
            double oben = oberkante - SpannKasten;
            druck.SetSpanning(true, WrgWidth + 2 * SpanOverhang,
                GetLimit(Medium.Fortluft).YLine - oben, GetLimit(Medium.Abluft).YLine - oben);
            druck.CanvasLeft = WrgX - SpanOverhang;
            druck.CanvasTop = oben;
            druck.ClearConnector();
            gesetzt.Add(druck);
        }

        return gesetzt;
    }

    // Auto-Layout für gerätelose ("generelle") IO-Punkte: Startpunkt der Reihe oben links.
    private const double GeneralIoStartX = 8.0;
    private const double GeneralIoStartY = 8.0;

    /// <summary>
    /// Positioniert die nicht an ein Gerät gebundenen ("generellen") IO-Punkte. Da es ohne
    /// Geräteanker keine relative Auto-Position gibt, werden sie in einer Reihe oben links
    /// NEBENEINANDER ausgelegt (statt alle deckungsgleich auf 0,0 zu stapeln); bei zu breiter
    /// Reihe wird umgebrochen. Manuell verschobene Punkte (<see cref="IoPointViewModel.HasManualPosition"/>)
    /// behalten ihre in ManualOffsetX/Y abgelegte absolute Position (kein Anker vorhanden).
    /// </summary>
    internal void RebuildUnattachedIoPointPositions()
    {
        const double canvasWidth = 1300.0;

        double x = GeneralIoStartX;
        double y = GeneralIoStartY;
        double rowHeight = 0;

        var anDerWrg = PlaceWrgPoints();

        // Luftzustands-Fühler (auch gerätelose, z. B. Frostschutzthermostat) liegen auf der Spur → hier ausnehmen.
        // Schaltschrank-Funktionen werden nicht gezeichnet und stehen deshalb hinten.
        foreach (var point in IoPoints
                     .Where(p => !p.AttachedDeviceId.HasValue && !p.IsDuctSensor && !anDerWrg.Contains(p))
                     .OrderBy(p => p.IsSchaltschrankFunktion))
        {
            point.SetSpanning(false);
            double w = point.RenderWidth;
            double h = point.RenderHeight;

            // Vom Nutzer platziert: absolute Position liegt in ManualOffsetX/Y.
            if (point.HasManualPosition)
            {
                point.CanvasLeft = point.ManualOffsetX;
                point.CanvasTop  = point.ManualOffsetY;
                point.ClearConnector();
                continue;
            }

            if (x + w > canvasWidth)   // Zeilenumbruch
            {
                x = GeneralIoStartX;
                y += rowHeight + IoOverlapGap;
                rowHeight = 0;
            }

            point.CanvasLeft = x;
            point.CanvasTop  = y;
            point.ClearConnector();
            x += w + IoOverlapGap;
            rowHeight = Math.Max(rowHeight, h);
        }
    }

    /// <summary>Removes all IO points attached to the device with the given ID.</summary>
    internal void RemoveIoPointsForDevice(int deviceId)
    {
        var toRemove = IoPoints.Where(p => p.AttachedDeviceId == deviceId).ToList();
        foreach (var p in toRemove)
            IoPoints.Remove(p);
    }

    // ── IO synchronisation helpers ─────────────────────────────────────────

    /// <summary>
    /// Synchronises <see cref="IoPoints"/> with the current <see cref="IoList"/>:
    /// <list type="bullet">
    ///   <item>Rule 1 – For each active <see cref="IoEntry"/> without a linked IoPoint, a new IoPoint is created.</item>
    ///   <item>Rule 3 – For each active <see cref="IoEntry"/> with an existing linked IoPoint, the IoPoint is updated.</item>
    ///   <item>Cleanup – IoPoints that reference an IoEntry no longer present in <see cref="IoList"/> are removed.</item>
    /// </list>
    /// </summary>
    internal void SyncIoListToIoPoints()
    {
        // Cleanup: remove IoPoints whose linked IoEntry is no longer in IoList
        var allEntryIds = IoList.Select(e => e.Id).ToHashSet();
        var orphaned = IoPoints
            .Where(p => p.IoEntryReferenceId.HasValue && !allEntryIds.Contains(p.IoEntryReferenceId.Value))
            .ToList();
        foreach (var op in orphaned)
        {
            IoPoints.Remove(op);
            if (op.AttachedDeviceId.HasValue)
            {
                var dev = Devices.FirstOrDefault(d => d.Id == op.AttachedDeviceId.Value);
                if (dev != null)
                    RebuildIoPointPositionsForDevice(dev);
            }
        }

        // Sync active entries to IoPoints (Rules 1 & 3)
        foreach (var entry in IoList)
        {
            if (entry.IsDeactivated) continue;

            var existingPoint = IoPoints.FirstOrDefault(p => p.IoEntryReferenceId == entry.Id);

            if (existingPoint == null)
            {
                // Rule 1: create a new IoPoint for this entry
                var signalType = IoEntryToSignalType(entry);
                var type       = IoEntryToIoPointType(entry);
                var device     = FindDeviceById(entry.SourceDeviceId);

                var vm = new IoPointViewModel
                {
                    Name               = entry.Tag,
                    Type               = type,
                    Placement          = IoPointViewModel.IsSensorType(type)
                                             ? IoPlacement.AfterDevice
                                             : IoPlacement.Above,
                    AttachedDeviceId   = device?.Id,
                    SignalType         = signalType,
                    Unit               = entry.Einheit,
                    Funktion           = entry.Bezeichnung,
                    IoEntryReferenceId = entry.Id,
                };
                IoPoints.Add(vm);

                if (device != null)
                    RebuildIoPointPositionsForDevice(device);
            }
            else
            {
                // Rule 3: update the existing IoPoint to reflect changes in the IoEntry.
                // Name is intentionally driven by IoEntry.Tag so schema and list stay in sync.
                existingPoint.Name     = entry.Tag;
                existingPoint.Unit     = entry.Einheit;
                existingPoint.Funktion = entry.Bezeichnung;

                // Apply SignalType override if one exists; otherwise derive from the entry.
                if (_ioPointOverrides.TryGetValue(entry.Id, out var ovr) && ovr.SignalType != null)
                    existingPoint.SignalType = ovr.SignalType;
                else
                    existingPoint.SignalType = IoEntryToSignalType(entry);

                // Preserve user-chosen Type and Placement.
                // Der Eintrag sagt, an welchem Apparat der Punkt sitzt. In älteren Ständen kann er
                // an einem anderen hängen, weil die laufende Nummer eines Filters weitergerutscht ist.
                if (entry.SourceDeviceId is int quelle && existingPoint.AttachedDeviceId is int bisher
                    && bisher != quelle && FindDeviceById(quelle) is not null)
                    existingPoint.AttachedDeviceId = quelle;

                // Ältere Stände: Meldungen ohne eigene Zuordnung (Betriebsmeldung des Rotors,
                // Brandfallklappen, Präsenzmelder) waren als Frostschutzthermostat angelegt.
                if (existingPoint.Type == IoPointType.FrostProtectionThermostat
                    && entry.IoPointTypeHint is { } richtigerTyp)
                    existingPoint.Type = richtigerTyp;
                // Der CO₂-Fühler war als Volumenstromfühler angelegt.
                if (existingPoint.Type == IoPointType.AirflowSensor && entry.Subtype == SensorSubtype.CO2)
                    existingPoint.Type = IoPointType.AirQualitySensor;
            }
        }

        // Frostschutzthermostate gehören nie in die Abluft/Fortluft → dort entfernen.
        RemoveFrostThermostatsOnExhaust();

        // Doppelte IO-Punkte (gleicher IO-Listen-Tag) auf einen zusammenführen — räumt Altbestände
        // aus lange fortgeführten Projekten auf (z. B. mehrere Frostschutzthermostate "B-FT").
        RemoveDuplicateIoPointsByTag();

        // Alle Punkte neu setzen: am Apparat, auf den Spuren, an der Wärmerückgewinnung.
        RebuildAllIoPointPositions();

        IoPointsCanvasView?.Refresh();
    }

    /// <summary>
    /// Entfernt doppelte IO-Punkte, die denselben IO-Listen-Tag tragen — pro aktivem Eintrag bleibt
    /// nur EIN Symbol (bevorzugt das verknüpfte). Räumt Altbestände aus lange fortgeführten Projekten
    /// auf (z. B. mehrere "B-FT"-Frostschutzthermostate). Manuell platzierte Punkte mit anderem
    /// Namen bleiben unangetastet.
    /// </summary>
    internal void RemoveDuplicateIoPointsByTag()
    {
        foreach (var entry in IoList)
        {
            if (entry.IsDeactivated) continue;

            var sameTag = IoPoints.Where(p => p.Name == entry.Tag).ToList();
            if (sameTag.Count <= 1) continue;

            var keep = sameTag.FirstOrDefault(p => p.IoEntryReferenceId == entry.Id) ?? sameTag[0];
            foreach (var dup in sameTag)
                if (!ReferenceEquals(dup, keep))
                    IoPoints.Remove(dup);
        }
    }

    /// <summary>
    /// Frostschutzthermostate gehören auf die Zuluft-/Eintrittsseite (Frostschutz ist eine
    /// Zuluft-/WRG-Sache). Ein an einen Abluft-/Fortluft-Apparat gebundener Frostschutzthermostat
    /// wird entfernt und ein evtl. verknüpfter IO-Listen-Eintrag deaktiviert (kommt nicht wieder).
    /// </summary>
    private void RemoveFrostThermostatsOnExhaust()
    {
        var exhaust = IoPoints.Where(p =>
            p.Type == IoPointType.FrostProtectionThermostat
            && p.AttachedDeviceId.HasValue
            && Devices.FirstOrDefault(d => d.Id == p.AttachedDeviceId.Value)
                is { Medium: Medium.Abluft or Medium.Fortluft })
            .ToList();

        foreach (var p in exhaust)
        {
            if (p.IoEntryReferenceId.HasValue)
            {
                var e = IoList.FirstOrDefault(x => x.Id == p.IoEntryReferenceId.Value);
                if (e != null)
                {
                    e.IsDeactivated = true;
                    _deactivatedIoEntryTags.Add(e.SourceKey ?? e.Tag);
                }
            }
            IoPoints.Remove(p);
        }
    }

    /// <summary>Converts an <see cref="IoEntry"/>'s direction and signal to a signal-type string (AI/AO/DI/DO).</summary>
    private static string IoEntryToSignalType(IoEntry entry) =>
        (entry.Richtung, entry.Signal) switch
        {
            (IoRichtung.Eingang,  IoSignalTyp.Digital) => "DI",
            (IoRichtung.Ausgang,  IoSignalTyp.Digital) => "DO",
            (IoRichtung.Eingang,  IoSignalTyp.Analog)  => "AI",
            (IoRichtung.Ausgang,  IoSignalTyp.Analog)  => "AO",
            _                                           => "",
        };

    /// <summary>
    /// Derives the best-fit <see cref="IoPointType"/> from an <see cref="IoEntry"/>.
    /// Uses the <see cref="IoEntry.Subtype"/> field when available for accurate sensor
    /// type mapping; falls back to category-based heuristics for non-sensor entries.
    /// </summary>
    /// <remarks>
    /// <c>internal</c> statt <c>private</c>, damit das Schaltschrank-Board dieselbe
    /// Zuordnung nutzen kann (es braucht sie, um Feld-IO von Schrankfunktion zu
    /// trennen) — statt die Heuristik ein zweites Mal nachzubauen.
    /// </remarks>
    internal static IoPointType IoEntryToIoPointType(IoEntry entry)
    {
        // Expliziter Typ-Hint hat Vorrang (Schalter-Typen, die Subtype/Kategorie nicht ausdrücken).
        if (entry.IoPointTypeHint.HasValue)
            return entry.IoPointTypeHint.Value;

        // Non-sensor categories: map directly from Kategorie
        switch (entry.Kategorie)
        {
            case IoKategorie.Aktor:
                return entry.Signal == IoSignalTyp.Analog
                    ? IoPointType.ValveActuator
                    : IoPointType.DamperActuator;
            case IoKategorie.Freigabe:     return IoPointType.FanEnable;
            case IoKategorie.Stoerung:     return IoPointType.FanFault;
            case IoKategorie.Betriebsart:  return IoPointType.OperatingIndicator;
            case IoKategorie.Verriegelung: return IoPointType.FanEnable;
        }

        // Sensor: use Subtype for accurate mapping
        if (entry.Subtype.HasValue)
        {
            return entry.Subtype.Value switch
            {
                SensorSubtype.Temperature           => IoPointType.TemperatureSensor,
                SensorSubtype.Humidity              => IoPointType.HumiditySensor,
                SensorSubtype.Pressure              => IoPointType.PressureSensor,
                SensorSubtype.DifferentialPressure  => IoPointType.DifferentialPressureSensor,
                SensorSubtype.CO2                   => IoPointType.AirQualitySensor,
                SensorSubtype.Airflow               => IoPointType.AirflowSensor,
                SensorSubtype.Frost                 => IoPointType.FrostProtectionThermostat,
                _                                   => IoPointType.TemperatureSensor,
            };
        }

        // Legacy fallback: digital sensors default to Frost, analog to Temperature
        return entry.Signal == IoSignalTyp.Digital
            ? IoPointType.FrostProtectionThermostat
            : IoPointType.TemperatureSensor;
    }

    /// <summary>
    /// Finds the schema device by its stable integer ID.
    /// Returns <see langword="null"/> if <paramref name="deviceId"/> is null or not found.
    /// </summary>
    private DeviceViewModel? FindDeviceById(int? deviceId)
    {
        if (!deviceId.HasValue) return null;
        return Devices.FirstOrDefault(d => d.Id == deviceId.Value);
    }
}
