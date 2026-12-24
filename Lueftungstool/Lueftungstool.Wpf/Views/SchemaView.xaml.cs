using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.Views.Controls;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Lueftungstool.Wpf.Views;

public partial class SchemaView : UserControl
{
    private bool _isDraggingDevice;
    private SchemaViewModel? _vmHooked;
    private bool _suppressAnlagenArtChange;

    // ------------------------------------------------------------------
    // Schema-Zoom (Strg+Mausrad zur Cursorposition + Zoom-Buttons + MMB-Pan)
    // Logik in ZoomPanController; hier bleiben nur die Button-Handler.
    // ------------------------------------------------------------------
    private readonly ZoomPanController _zoomPan;

    private void SchemaZoomIn_Click(object sender, RoutedEventArgs e) => _zoomPan.ZoomIn();
    private void SchemaZoomOut_Click(object sender, RoutedEventArgs e) => _zoomPan.ZoomOut();
    private void SchemaZoomReset_Click(object sender, RoutedEventArgs e) => _zoomPan.Reset();


    // ------------------------------------------------------------------
    // Input-Filter: Prozent (εT/εx) -> nur 0-9 sowie , oder .
    // ------------------------------------------------------------------
    private static readonly Regex _rxPercent = new(@"^[0-9\.,]+$");

    private void PercentOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;

        // nur 0-9 , .
        if (!_rxPercent.IsMatch(e.Text))
        {
            e.Handled = true;
            return;
        }

        // nur ein Dezimaltrennzeichen insgesamt
        if (e.Text is "." or ",")
        {
            if (tb.Text.Contains('.') || tb.Text.Contains(','))
                e.Handled = true;
        }
    }

    private void PercentOnly_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // verhindert Space
        if (e.Key == Key.Space)
            e.Handled = true;
    }

    private void PercentOnly_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.SourceDataObject.GetDataPresent(DataFormats.Text, true))
        {
            e.CancelCommand();
            return;
        }

        var paste = e.SourceDataObject.GetData(DataFormats.Text) as string ?? "";
        if (paste.Length == 0) return;

        // Quick check: nur erlaubte Zeichen
        if (!Regex.IsMatch(paste, @"^[0-9\.,]+$"))
        {
            e.CancelCommand();
            return;
        }

        // max. 1 Dezimaltrennzeichen im Paste
        int dots = 0, commas = 0;
        foreach (var c in paste)
        {
            if (c == '.') dots++;
            else if (c == ',') commas++;
        }
        if (dots + commas > 1)
            e.CancelCommand();

    }

    // ------------------------------------------------------------------
    // Input-Filter: Zahl (Temperaturen etc.) -> 0-9 , . und optional '-' am Anfang
    // (noch nicht im XAML verwendet, aber bereit)
    // ------------------------------------------------------------------
    private static readonly Regex _rxNumber = new(@"^[0-9\.,-]+$");
    private const int MAX_DECIMALS = 1;

    private void NumberOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;

        var proposed = BuildProposedText(tb, e.Text);
        e.Handled = !IsValidNumber_AllowMinus_OneDecimal(proposed);
    }

    private void NumberOnly_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox tb) return;

        if (!e.SourceDataObject.GetDataPresent(DataFormats.Text, true))
        {
            e.CancelCommand();
            return;
        }

        var paste = e.SourceDataObject.GetData(DataFormats.Text) as string ?? "";
        var proposed = BuildProposedText(tb, paste);

        if (!IsValidNumber_AllowMinus_OneDecimal(proposed))
            e.CancelCommand();
    }

    private static string BuildProposedText(TextBox tb, string insertText)
    {
        var current = tb.Text ?? "";
        var start = tb.SelectionStart;
        var length = tb.SelectionLength;

        if (start < 0) start = 0;
        if (start > current.Length) start = current.Length;
        if (length < 0) length = 0;
        if (start + length > current.Length) length = current.Length - start;

        return current.Remove(start, length).Insert(start, insertText);
    }

    private static bool IsValidNumber_AllowMinus_OneDecimal(string text)
    {
        text = (text ?? "").Trim();

        // Zwischenzustände erlauben
        if (text.Length == 0) return true;
        if (text == "-") return true;

        // Nur erlaubte Zeichen
        foreach (var ch in text)
            if (!(char.IsDigit(ch) || ch == '-' || ch == '.' || ch == ','))
                return false;

        // Minus nur am Anfang und nur einmal
        var minusCount = text.Count(c => c == '-');
        if (minusCount > 1) return false;
        if (minusCount == 1 && text[0] != '-') return false;

        // Dezimaltrenner: nur einer (entweder . oder ,)
        var dotCount = text.Count(c => c == '.');
        var commaCount = text.Count(c => c == ',');
        if (dotCount + commaCount > 1) return false;

        // Mindestens eine Ziffer (verhindert "." oder "-.")
        if (!text.Any(char.IsDigit)) return false;

        // Trenner-Position und Nachkommastellen begrenzen
        var sepIndex = text.IndexOfAny(new[] { '.', ',' });
        if (sepIndex >= 0)
        {
            // Trenner darf nicht direkt nach '-' kommen (erzwingt -0.5 statt -.5)
            if (sepIndex == 0) return false;
            if (sepIndex == 1 && text[0] == '-') return false;

            var decimals = text.Length - sepIndex - 1;
            if (decimals > MAX_DECIMALS) return false;
        }

        return true;
    }


    // ------------------------------------------------------------------
    // Rest: dein bestehender View-Code
    // ------------------------------------------------------------------
    private SchemaViewModel VM => (SchemaViewModel)DataContext;
    private void Device_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not FrameworkElement fe) return;
        if (fe.DataContext is not DeviceViewModel device) return;

        VM.ApplyDrag(device, e.HorizontalChange);

        // ✅ Linie live aktualisieren
        VM.RebuildUmluftLinks();
    }
    private void Device_DragStarted(object sender, DragStartedEventArgs e)
    {
        _isDraggingDevice = true;
    }
    private void Device_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        _isDraggingDevice = false;

        VM.RebuildUmluftLinks();
        VM.DevicesView?.Refresh();
        VM.DevicesCanvasView?.Refresh();
        VM.Recalculate();
    }

    // ── Gerät-Rechteck (Luftaufbereitungsgerät) Drag/Resize ──────────────────

    private void Geraet_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not FrameworkElement fe) return;
        if (fe.Tag is not string handle) return;

        // Deltas sind in Inhalts-/Canvas-Koordinaten (Thumb liegt unter der Zoom-LayoutTransform).
        VM.ApplyGeraetDrag(handle, e.HorizontalChange, e.VerticalChange);
    }

    private void Geraet_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        // Position/Grösse stehen in den ViewModel-Properties; Persistenz via Save/Autosave.
    }

    // ── Room-Link Drag ────────────────────────────────────────────────────

    private void RoomLink_DragStarted(object sender, DragStartedEventArgs e)
    {
    }

    private void RoomLink_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not FrameworkElement fe) return;
        if (fe.DataContext is not RoomLinkViewModel link) return;

        VM.ApplyRoomLinkDrag(link, e.HorizontalChange);
    }

    private void RoomLink_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        // Die Anlage rechnet damit nicht anders. Der luftseitige Abgleich schon: Er zählt die
        // Apparate zwischen Anschluss und Gerät.
        VM.RecalcHydraulicBalance();
    }

    private void RoomLink_MouseRightDown(object sender, MouseButtonEventArgs e)
    {
        // Selektion für ContextMenu vorbereiten – kein weiteres Handling nötig
    }

    private void RoomLink_Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not MenuItem mi) return;
        if (mi.DataContext is not RoomLinkViewModel link) return;

        vm.RemoveRoomLink(link);
    }

    private void OpenAnlageWizard_Click(object sender, RoutedEventArgs e)
    {
        var vm = VM;

        var dlg = new AnlageWizardDialog(vm.AnlagenArt) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true || dlg.Result is null)
            return;

        var options = dlg.Result;

        if (vm.Devices.Count > 0)
        {
            var answer = MessageBox.Show(
                "Es sind bereits Apparate vorhanden.\n\n" +
                "Ja = bestehende Kette ersetzen\n" +
                "Nein = neue Apparate anhängen\n" +
                "Abbrechen = nichts tun",
                "Anlagen-Schnellstart",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (answer == MessageBoxResult.Cancel)
                return;

            options.ReplaceExisting = answer == MessageBoxResult.Yes;
        }

        vm.ApplyAnlageTemplate(options);
    }

    private void AddRoomLink_Click(object sender, RoutedEventArgs e)
    {
        var vm = VM;
        var rooms = vm.AssignedRooms;

        if (rooms == null || !rooms.Any(r => r.IsAssigned))
        {
            MessageBox.Show(
                "Es sind keine Räume dieser Anlage zugewiesen.\nBitte zuerst Räume im Raumbuch zuweisen.",
                "Keine Räume",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var dlg = new AddRoomLinkDialog(rooms, zuluft: vm.AllowZul, abluft: vm.AllowAbl)
        {
            Owner = Window.GetWindow(this)
        };

        if (dlg.ShowDialog() == true && dlg.SelectedRoom is { } room)
            vm.AddRoomLink(room.Room.RoomId, dlg.SelectedMedium, room.DisplayName);
    }

    private void Device_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingDevice) return;

        if (sender is not FrameworkElement fe) return;
        if (fe.DataContext is not DeviceViewModel device) return;

        VM.SelectedDevice = device;
        OpenEditDialog(device, isNew: false);

        e.Handled = true;
    }


    private void OpenEditDialog(DeviceViewModel device, bool isNew)
    {
        if (DataContext is not SchemaViewModel vm) return;

        List<FeldDef> GetFieldsForTyp(ApparatTyp typ)
            => SchemaViewModel.APPARAT_FELDER.TryGetValue(typ, out var defs)
                ? defs
                : new List<FeldDef>();

        var library = App.Services?.GetService(typeof(ComponentLibraryService)) as ComponentLibraryService;
        var editVm = new DeviceEditViewModel(device, GetFieldsForTyp, vm.UseWinter, vm.FindUmluftPartner, library)
        {
            // Volumenstrom am Ort des Apparats (mit Umluft: nur der Anteil dieses Luftwegs)
            AnlagenVolumenstrom_m3h = vm.VolumeFlowAt(device),
        };


        var dlg = new DeviceEditDialog(editVm)
        {
            Owner = Window.GetWindow(this)
        };

        bool? result = dlg.ShowDialog();

        if (result == true)
        {
            device.NotifyParamsChanged();
            vm.Recalculate();
            vm.DevicesView?.Refresh();
            return;
        }

        // Wenn neu erstellt und abgebrochen: wieder entfernen
        if (isNew)
        {
            vm.SelectedDevice = device;
            if (vm.RemoveSelectedCommand.CanExecute(null))
                vm.RemoveSelectedCommand.Execute(null);
            vm.DevicesView?.Refresh();
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not MenuItem mi) return;
        if (mi.DataContext is not DeviceViewModel dev) return;

        vm.RemoveCommand.Execute(dev);
    }

    private void Device_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe) return;
        if (fe.DataContext is not DeviceViewModel device) return;

        VM.SelectedDevice = device;
    }

    private void Device_MouseRightDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not FrameworkElement fe) return;
        if (fe.DataContext is not DeviceViewModel d) return;

        vm.SelectedDevice = d;

        // Wichtig: NICHT e.Handled = true setzen,
        // sonst öffnet sich das ContextMenu nicht mehr.
    }


    private void Root_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var src = e.OriginalSource as DependencyObject;
        if (src == null) return;

        // Klick war auf einem Device oder RoomLink-Thumb -> NICHT löschen
        if (FindAncestor<Thumb>(src) != null) return;

        // Klick war in der Legende -> NICHT löschen (sonst wäre Selection sofort weg)
        if (FindAncestor<ListView>(src) != null) return;

        // sonst: Klick ins Leere / Toolbar / Hintergrund -> Selection löschen
        VM.SelectedDevice = null;
    }
    private static DependencyObject? SafeGetParent(DependencyObject d)
    {
        if (d is Visual || d is Visual3D)
            return VisualTreeHelper.GetParent(d);

        return LogicalTreeHelper.GetParent(d);
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match) return match;
            current = SafeGetParent(current);
        }
        return null;
    }
    private static DependencyObject? GetParentObject(DependencyObject child)
    {
        // Visual / Visual3D: normaler VisualTree
        if (child is Visual || child is Visual3D)
            return VisualTreeHelper.GetParent(child);

        // Text-Inlines (Run, Span, etc.)
        if (child is FrameworkContentElement fce)
            return fce.Parent;

        // Fallback: LogicalTree
        return LogicalTreeHelper.GetParent(child);
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem mi) return;
        if (mi.DataContext is not DeviceViewModel device) return;

        OpenEditDialog(device, isNew: false);
    }

    // ── IO-Punkte ─────────────────────────────────────────────────────────

    private static readonly Dictionary<string, IoPointType> _ioTypeTagMap = new()
    {
        { "TemperatureSensor",          IoPointType.TemperatureSensor          },
        { "HumiditySensor",             IoPointType.HumiditySensor             },
        { "PressureSensor",             IoPointType.PressureSensor             },
        { "DifferentialPressureSensor", IoPointType.DifferentialPressureSensor },
        { "FrostProtectionThermostat",  IoPointType.FrostProtectionThermostat  },
        { "AirflowSensor",              IoPointType.AirflowSensor              },
        { "DamperActuator",             IoPointType.DamperActuator             },
        { "ValveActuator",              IoPointType.ValveActuator              },
        { "FanEnable",                  IoPointType.FanEnable                  },
        { "FanFault",                   IoPointType.FanFault                   },
        { "OperatingIndicator",         IoPointType.OperatingIndicator         },
        { "EndSwitch",                  IoPointType.EndSwitch                  },
        { "FireDamperFeedback",         IoPointType.FireDamperFeedback         },
        { "OutdoorTemperatureSensor",   IoPointType.OutdoorTemperatureSensor   },
        { "RoomTemperatureSensor",      IoPointType.RoomTemperatureSensor      },
        { "AirQualitySensor",           IoPointType.AirQualitySensor           },
        { "RotationSpeedSensor",        IoPointType.RotationSpeedSensor        },
        { "Thermostat",                 IoPointType.Thermostat                 },
        { "RoomThermostat",             IoPointType.RoomThermostat             },
        { "Hygrostat",                  IoPointType.Hygrostat                  },
        { "DifferentialPressureSwitch", IoPointType.DifferentialPressureSwitch },
        { "RotationSpeedSwitch",        IoPointType.RotationSpeedSwitch        },
        { "FlowSwitch",                 IoPointType.FlowSwitch                 },
        { "SetpointAdjuster",           IoPointType.SetpointAdjuster           },
        { "FrequencyConverter",         IoPointType.FrequencyConverter         },
        { "TimeSwitch",                 IoPointType.TimeSwitch                 },
    };

    private void AddIoPoint_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not MenuItem mi) return;

        // The MenuItem's DataContext is the DeviceViewModel (inherited from parent ContextMenu)
        if (mi.DataContext is not DeviceViewModel device) return;

        var tag = mi.Tag as string;
        if (tag == null || !_ioTypeTagMap.TryGetValue(tag, out var ioType))
            return;

        var editVm = new IoPointEditViewModel
        {
            DeviceName = device.Name,
        };
        // Trigger default signal type / unit via the property setter
        editVm.SelectedType = ioType;

        var dlg = new IoPointEditDialog(editVm)
        {
            Owner = Window.GetWindow(this),
            Title = "IO-Punkt hinzufügen",
        };

        if (dlg.ShowDialog() != true)
            return;

        var point = vm.AddIoPoint(device.Id, editVm.SelectedType, editVm.SelectedPlacement, editVm.Name);
        point.SignalType = editVm.SignalType;
        point.Unit       = editVm.Unit;

        // Ensure the IO layer is visible after adding a point.
        if (vm.DisplayMode == SchemaDisplayMode.SchemaOnly)
            vm.DisplayMode = SchemaDisplayMode.SchemaAndIo;
    }

    private void IoPoint_Edit_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not MenuItem mi) return;
        if (mi.DataContext is not IoPointViewModel point) return;

        OpenIoPointEditDialog(vm, point);
    }

    private void IoPoint_Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not MenuItem mi) return;
        if (mi.DataContext is not IoPointViewModel point) return;

        vm.RemoveIoPoint(point);
    }

    private void IoPoint_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not FrameworkElement fe) return;
        if (fe.DataContext is not IoPointViewModel point) return;

        OpenIoPointEditDialog(vm, point);
        e.Handled = true;
    }

    private void IoPoint_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not FrameworkElement fe) return;
        if (fe.DataContext is not IoPointViewModel point) return;

        vm.ApplyIoPointDrag(point, e.HorizontalChange, e.VerticalChange);
    }

    private void IoPoint_ResetPosition_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not MenuItem mi) return;
        if (mi.DataContext is not IoPointViewModel point) return;

        vm.ResetIoPointPosition(point);
    }

    private void Regler_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not FrameworkElement fe) return;
        if (fe.DataContext is not RegelkreisViewModel rk) return;

        vm.ApplyRegelkreisDrag(rk.Key, e.HorizontalChange, e.VerticalChange);
    }

    private void Regler_ResetPosition_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is SchemaViewModel vm && sender is MenuItem { DataContext: RegelkreisViewModel rk })
            vm.ResetRegelkreisLage(rk.Key);
    }

    private void Regler_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Doppelklick auf den Regler → Sollwert-Editor (zeigt/bearbeitet die Regelkreis-Sollwerte).
        OpenRegelkreisSollwerte_Click(sender, e);
        e.Handled = true;
    }

    private void OpenRegelkreisSollwerte_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;

        // Modelle sicher aktuell halten (auch wenn das Overlay aus ist).
        vm.RebuildRegelkreise();

        var dlgVm = new RegelkreisSollwerteViewModel(vm.RegelkreisModelle, vm.RegelkreisSollwertOverrides);
        var dlg = new RegelkreisSollwerteDialog(dlgVm) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true)
            vm.ApplyRegelkreisSollwerte(dlgVm.BuildOverrides());
    }

    private void AnlagenArt_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressAnlagenArtChange) return;
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not ComboBox combo) return;
        if (combo.SelectedValue is not AnlagenArt target) return;
        if (target == vm.AnlagenArt) return;

        if (vm.CanSwitchTo(target, out var reason))
        {
            vm.ApplyAnlagenArt(target);
        }
        else
        {
            MessageBox.Show(reason, "Anlagenart wechseln nicht möglich",
                MessageBoxButton.OK, MessageBoxImage.Warning);

            // Auswahl visuell auf den aktuellen (unveränderten) Wert zurücksetzen.
            _suppressAnlagenArtChange = true;
            try { combo.SelectedValue = vm.AnlagenArt; }
            finally { _suppressAnlagenArtChange = false; }
        }
    }

    private void OpenIoPointEditDialog(SchemaViewModel vm, IoPointViewModel point)
    {
        var deviceName = point.AttachedDeviceId.HasValue
            ? vm.Devices.FirstOrDefault(d => d.Id == point.AttachedDeviceId.Value)?.Name ?? ""
            : "";

        var editVm = new IoPointEditViewModel { DeviceName = deviceName };
        editVm.LoadFrom(point);

        var dlg = new IoPointEditDialog(editVm)
        {
            Owner = Window.GetWindow(this),
            Title = "IO-Punkt bearbeiten",
        };

        if (dlg.ShowDialog() != true)
            return;

        var oldPlacement = point.Placement;
        editVm.ApplyTo(point);

        // If this IO point is linked to a generated IoEntry, record an override so the
        // user's changes survive the next re-generation cycle (Name → Tag, Unit → Einheit,
        // SignalType). Type and Placement are already preserved by SyncIoListToIoPoints Rule 3.
        if (point.IoEntryReferenceId.HasValue)
            vm.RecordIoPointOverride(point, editVm);

        // Rebuild positions in case placement changed
        if (point.AttachedDeviceId.HasValue)
        {
            var device = vm.Devices.FirstOrDefault(d => d.Id == point.AttachedDeviceId.Value);
            if (device != null)
                vm.RebuildIoPointPositionsForDevice(device);
        }
    }

    public SchemaView()
    {
        InitializeComponent();

        // Ohne Strg scrollt das Rad weiter — vertikales Scrollen ist im Schema
        // die Hauptnavigation.
        _zoomPan = new ZoomPanController(SchemaScrollViewer, SchemaZoom)
        {
            Min = 0.3,
            Max = 4.0,
            Step = 1.1,
            RequireCtrlForWheel = true,
        };
        _zoomPan.ZoomChanged += z =>
        {
            if (ZoomLabel != null) ZoomLabel.Text = $"{z * 100:0}%";
        };

        DataContextChanged += SchemaView_DataContextChanged;
        Loaded += (_, __) => SchemaView_DataContextChanged(this, default);
    }

    // ------------------------------------------------------------------
    // Inline-Edit: Name-Spalte in der Apparate-Liste
    // ------------------------------------------------------------------

    private void DeviceName_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox tb) return;

        tb.IsReadOnly = false;
        tb.SelectAll();
        tb.Focus();
        e.Handled = true;
    }

    private void DeviceName_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb) return;

        tb.IsReadOnly = true;

        if (DataContext is SchemaViewModel vm)
        {
            vm.DevicesView?.Refresh();
            vm.Recalculate();
        }
    }

    private void DeviceName_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox tb) return;

        if (e.Key == Key.Enter)
        {
            tb.IsReadOnly = true;

            // Fokus zurück auf ListView
            if (VisualTreeHelper.GetParent(tb) is FrameworkElement parent)
                parent.Focus();

            if (DataContext is SchemaViewModel vm)
            {
                vm.DevicesView?.Refresh();
                vm.Recalculate();
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            // Änderung verwerfen
            tb.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
            tb.IsReadOnly = true;

            if (VisualTreeHelper.GetParent(tb) is FrameworkElement parent)
                parent.Focus();

            e.Handled = true;
        }
    }

    private void OctaveBand_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (DataContext is SchemaViewModel vm)
            vm.BeginSoundBandEdit();
    }

    private void OctaveBand_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (DataContext is SchemaViewModel vm)
            vm.EndSoundBandEdit();
    }


    private void SchemaView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // alte VM abhängen
        if (_vmHooked != null)
            _vmHooked.PropertyChanged -= Vm_PropertyChanged;

        _vmHooked = DataContext as SchemaViewModel;

        // neue VM anhängen
        if (_vmHooked != null)
            _vmHooked.PropertyChanged += Vm_PropertyChanged;
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SchemaViewModel.LastAddedDevice))
        {
            var vm = (SchemaViewModel)DataContext;
            // Beim Anwenden einer Vorlage werden viele Geräte im Batch hinzugefügt —
            // dann NICHT den Einzel-Edit-Dialog öffnen (der ist nur fürs manuelle Add).
            if (vm.SuppressNewDeviceAutoEdit) return;
            if (vm.LastAddedDevice != null)
            {
                var dev = vm.LastAddedDevice;
                vm.LastAddedDevice = null; // Trigger zurücksetzen
                OpenEditDialog(dev, isNew: true);
            }
        }
    }

    private void ApplyDeviceLegendLayout(bool expanded)
    {
        // Kann beim XAML-Init noch null sein -> Guard
        if (RowDeviceLegend == null || RowLegendSplitter == null || LegendSplitter == null)
            return;

        if (expanded)
        {
            RowDeviceLegend.Height = new GridLength(1, GridUnitType.Star); // wieder resizable
            RowLegendSplitter.Height = new GridLength(10);
            LegendSplitter.Visibility = Visibility.Visible;
        }
        else
        {
            RowDeviceLegend.Height = GridLength.Auto;      // nur Header
            RowLegendSplitter.Height = new GridLength(0);  // Splitter weg
            LegendSplitter.Visibility = Visibility.Collapsed;
        }
    }

    private void DeviceLegendExpander_Collapsed(object sender, RoutedEventArgs e)
    {
        // Während InitializeComponent kann Expanded/Collapsed feuern -> ignorieren
        if (!IsLoaded) return;
        ApplyDeviceLegendLayout(expanded: false);
    }

    private void DeviceLegendExpander_Expanded(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        ApplyDeviceLegendLayout(expanded: true);
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        // Nach Loaded ist alles vorhanden -> einmal sauber synchronisieren
        ApplyDeviceLegendLayout(DeviceLegendExpander.IsExpanded);

        // Vorlagen-Chips füllen (Datei-IO bewusst außerhalb des VM-Konstruktors)
        if (DataContext is SchemaViewModel vm && vm.SchemaTemplates.Count == 0)
            vm.LoadSchemaTemplates();
    }

    // ── Schema-Vorlagen: Chips (Klick = anwenden/switchen, Rechtsklick = bearbeiten), „+" = speichern ──

    private void TemplateChip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not SchemaTemplateVm tpl) return;
        e.Handled = true;

        if (e.ClickCount == 2)
        {
            // Doppelklick: Vorlage bearbeiten (Popup).
            _vorlagenKlick?.Stop();
            OpenTemplateDialog(tpl);
            return;
        }

        if (VM.Devices.Count == 0)
        {
            WendeVorlageAn(tpl.Dto);
            return;
        }

        // Vor der Rückfrage abwarten, ob ein zweiter Klick folgt – sonst käme der Doppelklick
        // zum Bearbeiten nie an.
        _vorlagenKlick?.Stop();
        _vorlagenKlick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(GetDoubleClickTime()) };
        _vorlagenKlick.Tick += (timer, _) =>
        {
            ((DispatcherTimer)timer!).Stop();
            WendeVorlageAn(tpl.Dto);
        };
        _vorlagenKlick.Start();
    }

    private DispatcherTimer? _vorlagenKlick;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    /// <summary>Ersetzt die Apparate des Schemas durch die der Vorlage, nach Rückfrage.</summary>
    private void WendeVorlageAn(Persistence.SchemaTemplateDto vorlage)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (vm.RueckfrageVorVorlage(vorlage.Name) is { } frage
            && !StyledMessageDialog.ShowConfirmation(frage, "Vorlage anwenden", Window.GetWindow(this)))
            return;

        vm.ApplySchemaTemplate(vorlage, replaceExisting: true);
    }

    private void TemplateChip_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        // Rechtsklick: bearbeiten, ohne die Vorlage vorher anzuwenden.
        if (sender is not FrameworkElement fe || fe.DataContext is not SchemaTemplateVm tpl) return;
        e.Handled = true;
        OpenTemplateDialog(tpl);
    }

    private void SaveTemplate_Click(object sender, RoutedEventArgs e)
    {
        var vm = VM;
        if (vm.Devices.Count == 0)
        {
            MessageBox.Show(
                "Das Schema ist leer — zuerst Apparate hinzufügen (z. B. Vorlage „Basic“ anwenden).",
                "Vorlage speichern", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new RenameDialog("Vorlage speichern", "Neue Vorlage") { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(dlg.NewName)) return;

        vm.SaveCurrentAsTemplate(dlg.NewName.Trim());
    }

    private void OpenTemplateDialog(SchemaTemplateVm tpl)
    {
        var vm = VM;
        var dlg = new Lueftungstool.Wpf.Dialogs.SchemaTemplateDialog(tpl.Dto) { Owner = Window.GetWindow(this) };
        var ok = dlg.ShowDialog() == true;

        // Symbol-Importe wirken sofort app-weit — Canvas auffrischen, auch bei Abbruch.
        if (dlg.SymbolsChanged)
            vm.DevicesCanvasView?.Refresh();

        if (!ok || dlg.ResultTemplate is not { } result) return;

        if (dlg.DeleteRequested)
        {
            vm.DeleteSchemaTemplate(tpl.Dto.Id);
            return;
        }

        vm.UpdateSchemaTemplate(result); // bei „Basic" no-op (IsBuiltIn)

        if (dlg.ApplyRequested)
            WendeVorlageAn(result);
    }
}
