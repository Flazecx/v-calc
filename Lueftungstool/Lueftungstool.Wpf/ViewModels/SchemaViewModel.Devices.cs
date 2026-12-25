using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Utilities;
using Lueftungstool.Wpf.Views;
using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    [ObservableProperty] private bool showDeviceLabelsOnBlocks = false; // Default: aus
    partial void OnShowDeviceLabelsOnBlocksChanged(bool value)
    {
        DevicesCanvasView.Refresh();
    }

    [ObservableProperty] private DeviceViewModel? selectedDevice;

    [ObservableProperty] private bool showAulDevices = true;
    [ObservableProperty] private bool showAblDevices = true;
    [ObservableProperty] private bool showZulDevices = true;
    [ObservableProperty] private bool showFolDevices = true;
    [RelayCommand] private void AddAul() => AddDeviceInternal(Medium.Aussenluft, VorschlagFuer(Medium.Aussenluft));
    [RelayCommand] private void AddAbl() => AddDeviceInternal(Medium.Abluft, VorschlagFuer(Medium.Abluft));
    [RelayCommand] private void AddZul() => AddDeviceInternal(Medium.Zuluft, VorschlagFuer(Medium.Zuluft));
    [RelayCommand] private void AddFol() => AddDeviceInternal(Medium.Fortluft, VorschlagFuer(Medium.Fortluft));

    /// <summary>
    /// Vorschlag für den nächsten Apparat eines Luftwegs: der erste, der von der Grundkette noch
    /// fehlt – von links nach rechts, weil neue Apparate rechts angefügt werden. Ein zweiter
    /// Ventilator auf derselben Luftseite wird nie vorgeschlagen. Ist die Kette vollständig, bleibt
    /// der Schalldämpfer bzw. in der Abluft der Filter; der Dialog bietet alle Typen zur Wahl an.
    /// </summary>
    internal ApparatTyp VorschlagFuer(Medium medium)
    {
        var luftseite = medium is Medium.Aussenluft or Medium.Zuluft
            ? new[] { Medium.Aussenluft, Medium.Zuluft }
            : new[] { Medium.Abluft, Medium.Fortluft };

        bool Vorhanden(ApparatTyp typ) => Devices.Any(d => d.Typ == typ
            && (typ == ApparatTyp.Ventilator ? luftseite.Contains(d.Medium) : d.Medium == medium));

        var kette = Services.AnlageTemplateBuilder.Grundkette(medium);
        var folge = FlowsLeftToRight(medium) ? kette : kette.Reverse();
        foreach (var typ in folge)
            if (!Vorhanden(typ))
                return typ;

        return medium == Medium.Abluft ? ApparatTyp.Filter : ApparatTyp.Schalldaempfer;
    }

    private void AddDeviceInternal(Medium medium, ApparatTyp typ, string? regelTyp = null)
    {
        var id = _nextId++;

        var baseName = ApparatUtilities.GetLabel(typ);
        var typNr = Devices.Count(d => d.Typ == typ && d.Medium == medium) + 1;
        var name = typNr == 1 ? baseName : $"{baseName} #{typNr}";

        var width = GetDeviceWidth(typ);
        var height = Config.SchemaLayout.GetDeviceHeight(typ);
        double? linksVorher = Devices.Count > 0 ? Devices.Min(d => d.X) : null;
        double? rechtsVorher = Devices.Count > 0 ? Devices.Max(d => d.X + d.Width) : null;
        var lagenVorher = Devices.Select(d => (d, d.X)).ToList();
        var rahmenVorher = (GeraetX, GeraetWidth);
        SchaffePlatzAmGeraet(medium, width);
        var dev = new DeviceViewModel(id, medium, name, GetNextXFor(medium, width), 0)
        {
            Typ = typ,
            TypNumber = typNr,
            Width = width,
            Height = height,
            // Standard-Regelungsart vorbelegen (bewusst änderbar) — ohne sie
            // erzeugt der Apparat keine I/O-Punkte. Eine explizit übergebene
            // Regelungsart (z. B. aus dem Schnellstart-Assistenten) hat Vorrang.
            RegelTyp = regelTyp ?? RegelTypDefaults.For(typ) ?? "",
        };

        dev.NotifyParamsChanged();
        InitParamsFromDefaults(dev);

        // Y sofort auf die richtige Spur setzen (spur- und WRG-abhängig via
        // GetLimit). Sonst erscheint das Gerät kurz bei Y=0: RequestSnap ist im
        // Assistenten-Batch (_suppressRecalc) unterdrückt und liefe erst am Ende.
        SnapDeviceToTrack(dev);

        Devices.Add(dev);
        WeiteGeraetRahmenNachLinks(linksVorher);
        if (rechtsVorher is { } rechts)
            WeiteGeraetRahmenNachRechts(rechts); // rechts des Geräts kommen neue Apparate aussen dazu

        RequestSnap();
        RequestRecalc();

        _vorNeuemApparat = (dev, lagenVorher, rahmenVorher.GeraetX, rahmenVorher.GeraetWidth);
        LastAddedDevice = dev;
    }

    /// <summary>Lagen und Rahmen vor dem letzten Hinzufügen – für «Abbrechen» im Dialog des neuen Apparats.</summary>
    private (DeviceViewModel Apparat, List<(DeviceViewModel Apparat, double X)> Lagen, double GeraetX, double GeraetWidth)? _vorNeuemApparat;

    /// <summary>
    /// Nimmt einen eben hinzugefügten Apparat wieder weg, weil sein Dialog abgebrochen wurde: Das
    /// Schema steht danach wie vorher – auch die Apparate, die ihm Platz gemacht haben, und der
    /// Rahmen. Kein Schritt für «Rückgängig», denn es ist nichts geschehen.
    /// </summary>
    public void VerwirfNeuenApparat(DeviceViewModel apparat)
    {
        var vorher = _vorNeuemApparat;
        _vorNeuemApparat = null;
        if (!Devices.Contains(apparat))
            return;

        if (ReferenceEquals(SelectedDevice, apparat))
            SelectedDevice = null;
        RemoveIoPointsForDevice(apparat.Id);
        Devices.Remove(apparat);

        if (vorher is { } v && ReferenceEquals(v.Apparat, apparat))
        {
            foreach (var (nachbar, x) in v.Lagen)
                if (Devices.Contains(nachbar))
                    nachbar.X = x;
            GeraetX = v.GeraetX;
            GeraetWidth = v.GeraetWidth;
            if (apparat.Id == _nextId - 1)
                _nextId--;
        }

        RequestSnap();
        RequestRecalc();
        DevicesView?.Refresh();
    }
    /// <summary>
    /// Wendet eine Anlagen-Vorlage (Schnellstart-Assistent) an: optionales Leeren
    /// der bestehenden Kette, WRG-/Frost-Einstellungen und die generierte
    /// Apparatekette. Alles in einem Batch mit unterdrücktem Recalc; am Ende
    /// genau ein Recalc + Regeltechnik-Rebuild. Wie bei <see cref="ApplySchemaTemplate"/>
    /// öffnet die View während des Batches keinen «Apparat bearbeiten»-Dialog.
    /// </summary>
    public void ApplyAnlageTemplate(AnlageTemplateOptions options)
    {
        var plan = AnlageTemplateBuilder.Build(options, AnlagenArt);

        _suppressRecalc = true;
        SuppressNewDeviceAutoEdit = true;
        try
        {
            if (options.ReplaceExisting)
            {
                Devices.Clear();
                SelectedDevice = null;
                _nextId = 1;
                _regelkreisOffsets.Clear(); // galten der alten Kette
            }

            WrgEnabled = plan.WrgEnabled;
            if (plan.WrgEnabled)
                SelectedWrgTyp = plan.WrgTyp;
            FrostschutzEnabled = plan.FrostschutzEnabled;

            // Der Plan nennt die Apparate je Luftweg in Luftrichtung. Plätze werden von links
            // vergeben; ein Luftweg, der im Schema von rechts nach links strömt, wird deshalb
            // rückwärts aufgebaut. So steht der Filter in jeder Anlagenart vor dem Ventilator.
            foreach (var luftweg in plan.Devices.GroupBy(d => d.Medium))
            {
                var folge = FlowsLeftToRight(luftweg.Key) ? luftweg.AsEnumerable() : luftweg.Reverse();
                foreach (var spec in folge)
                    AddDeviceInternal(spec.Medium, spec.Typ, spec.RegelTyp);
            }

            // Umluft: Abgriff und Umluftklappe zum Paar verbinden – sonst wird nicht gemischt.
            PairUnlinkedUmluft();
        }
        finally
        {
            _suppressRecalc = false;
            SuppressNewDeviceAutoEdit = false;
            // Kein Auto-Edit-Dialog für den zuletzt vom Assistenten hinzugefügten Apparat.
            LastAddedDevice = null;
        }

        RequestSnap();
        if (options.ReplaceExisting)
            InitGeraetRahmenDefault(force: true); // neue Kette, neuer Rahmen
        RequestRecalc();
        RebuildDerivedControlConcept();
        DevicesView?.Refresh();
        DevicesCanvasView?.Refresh();
        RebuildUmluftLinks();
    }

    private double GetDeviceWidth(ApparatTyp typ)
        => Config.SchemaLayout.GetDeviceWidth(typ);

    public bool HasSelection => SelectedDevice != null;

    public bool CanMoveUp => SelectedDevice != null && Devices.IndexOf(SelectedDevice) > 0;
    public bool CanMoveDown => SelectedDevice != null && Devices.IndexOf(SelectedDevice) < Devices.Count - 1;

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp()
    {
        if (SelectedDevice == null) return;
        var idx = Devices.IndexOf(SelectedDevice);
        if (idx <= 0) return;

        Devices.Move(idx, idx - 1);
        DevicesView?.Refresh();
        DevicesCanvasView?.Refresh();
        NotifyMoveCanExecuteChanged();
        RequestSnap();
        RequestRecalc();
    }

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown()
    {
        if (SelectedDevice == null) return;
        var idx = Devices.IndexOf(SelectedDevice);
        if (idx < 0 || idx >= Devices.Count - 1) return;

        Devices.Move(idx, idx + 1);
        DevicesView?.Refresh();
        DevicesCanvasView?.Refresh();
        NotifyMoveCanExecuteChanged();
        RequestSnap();
        RequestRecalc();
    }

    private void NotifyMoveCanExecuteChanged()
    {
        OnPropertyChanged(nameof(CanMoveUp));
        OnPropertyChanged(nameof(CanMoveDown));
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedDeviceChanged(DeviceViewModel? value)
    {
        foreach (var d in Devices)
            d.IsSelected = false;

        if (value != null)
            value.IsSelected = true;

        // falls irgendwo im UI an HasSelection gebunden wird:
        OnPropertyChanged(nameof(HasSelection));

        // Buttons/Menu Enable/Disable aktualisieren
        RemoveSelectedCommand.NotifyCanExecuteChanged();
        RenameSelectedCommand.NotifyCanExecuteChanged();
        NotifyMoveCanExecuteChanged();

        // WICHTIG:
        // DevicesCanvasView.Refresh() NICHT hier aufrufen.
        // Das Refresh kann beim ersten Klick den Thumb neu erzeugen -> DragStarted kommt nicht sauber durch.
    }


    partial void OnShowAulDevicesChanged(bool value)
    {
        DevicesView.Refresh();
        DevicesCanvasView.Refresh();
        RebuildUmluftLinks();
    }

    partial void OnShowAblDevicesChanged(bool value)
    {
        DevicesView.Refresh();
        DevicesCanvasView.Refresh();
        RebuildUmluftLinks();
    }

    partial void OnShowZulDevicesChanged(bool value)
    {
        DevicesView.Refresh();
        DevicesCanvasView.Refresh();
        RebuildUmluftLinks();
    }

    partial void OnShowFolDevicesChanged(bool value)
    {
        DevicesView.Refresh();
        DevicesCanvasView.Refresh();
        RebuildUmluftLinks();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RemoveSelected()
    {
        if (SelectedDevice == null) return;

        // Remove() setzt SelectedDevice bereits auf null wenn nötig
        Remove(SelectedDevice);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RenameSelected()
    {
        if (SelectedDevice == null) return;

        var dlg = new RenameDialog(SelectedDevice.Name ?? "Apparat")
        {
            Owner = WindowHelper.FindMainWindow()
        };

        if (dlg.ShowDialog() == true)
        {
            var newName = dlg.NewName?.Trim();
            if (!string.IsNullOrWhiteSpace(newName))
                SelectedDevice.Name = newName;

            DevicesView?.Refresh();
            RequestRecalc(); // aktualisiert auch DuctLoss-Auto-Gerätezeilen
        }
    }

    private void Devices_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (DeviceViewModel dev in e.NewItems)
            {
                // Jeder Apparat zeigt die Werte der gerechneten Jahreszeit – auch einer, der erst
                // jetzt dazukommt (neu angelegt, geladen, aus einer Vorlage). Vor dem Anhängen
                // des Hörers, damit das Setzen keine Neuberechnung auslöst.
                dev.UseWinterContext = UseWinter;
                dev.IsFlowReversed = !FlowsLeftToRight(dev.Medium);
                dev.PropertyChanged += Device_PropertyChanged;
            }

        if (e.OldItems != null)
            foreach (DeviceViewModel dev in e.OldItems)
                dev.PropertyChanged -= Device_PropertyChanged;

        // Die ganze Kette wurde ersetzt (anderes Projekt, Vorlage, Assistent): Die Schritte
        // davor beziehen sich auf Apparate, die es nicht mehr gibt.
        if (e.Action == NotifyCollectionChangedAction.Reset)
            _historyService.Clear();

        // Entfernte Apparate aus den eigenen Schall-Reihenfolgen nehmen
        if (e.Action != NotifyCollectionChangedAction.Add)
            PruneSoundOrder();

        // bei Geräte-Add/Remove Schall neu rechnen
        RecalcSound();
    }

    /// <summary>
    /// Gibt einem Apparat nach dem Typwechsel die Masse seines neuen Symbols. Die Kante am Gerät
    /// bleibt stehen; die Nachbarn auf der anderen Seite rücken nur soweit nötig, in derselben
    /// Reihenfolge. Reicht der Platz nicht, bleibt alles stehen und lässt sich von Hand ordnen.
    /// </summary>
    private void PasseMasseAnTypAn(DeviceViewModel apparat)
    {
        double breite = GetDeviceWidth(apparat.Typ);
        double hoehe = Config.SchemaLayout.GetDeviceHeight(apparat.Typ);
        if (apparat.Width == breite && apparat.Height == hoehe)
            return;

        var gap = Config.SchemaLayout.DeviceGap;
        var lim = GetLimit(apparat.Medium);
        bool linksDesGeraets = IsUnitRightOf(apparat.Medium);
        double linksVorher = Devices.Min(d => d.X);
        double rechtsVorher = Devices.Max(d => d.X + d.Width);

        // Links des Geräts bleibt die rechte Kante, rechts davon die linke.
        double x = linksDesGeraets ? apparat.X + apparat.Width - breite : apparat.X;
        x = Math.Clamp(x, lim.XMin, Math.Max(lim.XMin, lim.XMax - breite));

        var nachbarn = Devices.Where(d => d.Medium == apparat.Medium && !ReferenceEquals(d, apparat));
        List<(DeviceViewModel Apparat, double X)>? neueLagen;
        if (linksDesGeraets)
        {
            neueLagen = new();
            double kante = x;
            foreach (var d in nachbarn.Where(d => d.X < apparat.X).OrderByDescending(d => d.X).ThenByDescending(d => d.Id))
            {
                double ziel = Math.Min(d.X, kante - gap - d.Width);
                if (ziel >= d.X) break; // ab hier ist Platz
                if (ziel < lim.XMin || d.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff)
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
            neueLagen = PlaneNachruecken(apparat.Medium,
                nachbarn.Where(d => d.X > apparat.X).OrderBy(d => d.X).ThenBy(d => d.Id), x + breite);
        }

        apparat.Width = breite;
        apparat.Height = hoehe;
        apparat.X = x;
        foreach (var (nachbar, lage) in neueLagen ?? new())
            nachbar.X = lage;

        SnapDeviceToTrack(apparat);
        WeiteGeraetRahmenNachLinks(linksVorher);
        WeiteGeraetRahmenNachRechts(rechtsVorher);
        RebuildIoPointPositionsForDevice(apparat);
        RebuildUmluftLinks();
    }

    private void Device_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressRecalc) return;
        if (_suppressUmlSync) return;

        // Saison/Active-Flags -> UML Sync + Recalc
        if (e.PropertyName == nameof(DeviceViewModel.ActiveSummer) ||
            e.PropertyName == nameof(DeviceViewModel.ActiveWinter))
        {
            if (sender is DeviceViewModel dev && dev.Typ == ApparatTyp.Mischbox)
                SyncUmluftFromMischbox(dev);

            DevicesCanvasView.Refresh();
            RebuildUmluftLinks();
            RequestRecalc();
            return;
        }

        // X (Dragging): nur dann Schall neu rechnen, wenn sich die Reihenfolge nach X wirklich ändert
        if (e.PropertyName == nameof(DeviceViewModel.X))
        {
            var selectedMedium = SelectedSoundMedium switch
            {
                "AUL" => Medium.Aussenluft,
                "ZUL" => Medium.Zuluft,
                "ABL" => Medium.Abluft,
                "FOL" => Medium.Fortluft,
                _ => Medium.Aussenluft
            };

            if (sender is DeviceViewModel devX && devX.Medium == selectedMedium)
            {
                if (UpdateSoundChainKey(devX.Medium))
                    RequestSoundRecalcDebounced();
            }

            // Update IO point positions when device moves horizontally
            if (sender is DeviceViewModel devIoX)
                RebuildIoPointPositionsForDevice(devIoX);
            return;
        }

        // Y (Snapping): update IO point positions when device moves vertically
        if (e.PropertyName == nameof(DeviceViewModel.Y))
        {
            if (sender is DeviceViewModel devIoY)
                RebuildIoPointPositionsForDevice(devIoY);
            return;
        }

        // Schall: Je Strang gibt es einen Auslass – eine neue Kennzeichnung löst die bisherige ab.
        // Die Neuberechnung folgt mit dem ParamsSummary-Signal derselben Eingabe.
        if (e.PropertyName == nameof(DeviceViewModel.SoundIstAuslass))
        {
            if (sender is DeviceViewModel auslass && auslass.SoundIstAuslass)
                foreach (var anderer in BuildSoundChain(auslass.Medium))
                    if (!ReferenceEquals(anderer, auslass) && anderer.SoundIstAuslass)
                        anderer.SoundIstAuslass = false;
            return;
        }

        // Anderer Typ, anderes Symbol: Breite und Höhe sofort nachführen, nicht erst beim Öffnen.
        if (e.PropertyName == nameof(DeviceViewModel.Typ) && sender is DeviceViewModel umgestellt)
            PasseMasseAnTypAn(umgestellt);

        // Schall: Trigger bei relevanten Änderungen
        if (e.PropertyName == nameof(DeviceViewModel.IncludeSound)
         || e.PropertyName == nameof(DeviceViewModel.SoundIsSource)
         || e.PropertyName == nameof(DeviceViewModel.SoundIsDamper)
         || e.PropertyName == nameof(DeviceViewModel.SoundCount)
         || e.PropertyName == nameof(DeviceViewModel.SoundMode)
         || e.PropertyName == nameof(DeviceViewModel.ParamsSummary) // Oktavwerte
         || e.PropertyName == nameof(DeviceViewModel.Typ)
         || e.PropertyName == nameof(DeviceViewModel.LinkId)
         )
        {
            // Reine Wertänderungen (Oktavbänder, Anzahl): sofort in-place aktualisieren –
            // kein Debounce-Timer, kein Collection-Rebuild → keine sichtbare Berechnungspause.
            if (e.PropertyName == nameof(DeviceViewModel.ParamsSummary)
             || e.PropertyName == nameof(DeviceViewModel.SoundCount))
            {
                RecalcSound();
                return;
            }

            // Strukturelle Änderungen (Zeilen werden hinzugefügt/entfernt): Debounce beibehalten.
            RequestSoundRecalcDebounced();
        }

    }
}
