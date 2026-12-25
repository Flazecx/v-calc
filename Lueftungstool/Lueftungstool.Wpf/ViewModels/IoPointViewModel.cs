using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for a single IO point displayed in the schema canvas.
/// </summary>
public partial class IoPointViewModel : ObservableObject
{
    // IO point symbol dimensions used for canvas position computation.
    // Functions (actuators, enables, faults): rectangle
    public const double SymbolWidth = 20;
    public const double SymbolHeight = 16;
    // Sensors (T, rF, P, dP, FS, Q): circle on the duct line
    public const double SensorDiameter = 20;
    private const double Gap = 3;

    /// <summary>Unique identifier of this IO point.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>Display name of the IO point.</summary>
    [ObservableProperty] private string name = "";

    /// <summary>Functional type of the IO point.</summary>
    [ObservableProperty] private IoPointType type;

    /// <summary>Placement relative to the attached device.</summary>
    [ObservableProperty] private IoPlacement placement = IoPlacement.Above;

    /// <summary>Signal type: AI, AO, DI, or DO.</summary>
    [ObservableProperty] private string signalType = "";

    /// <summary>Engineering unit (e.g. "°C", "Pa", "%").</summary>
    [ObservableProperty] private string unit = "";

    /// <summary>Function description of the IO point (e.g., "Regelgrösse Zulufttemperatur").</summary>
    [ObservableProperty] private string funktion = "";

    /// <summary>
    /// Integer ID of the schema device this IO point is attached to.
    /// Corresponds to <see cref="DeviceViewModel.Id"/>.
    /// </summary>
    public int? AttachedDeviceId { get; set; }

    /// <summary>
    /// Reference to the logical <see cref="Lueftungstool.Wpf.Models.IoEntry"/> this IO point was
    /// created from. Used to keep schema and IO list in sync.
    /// </summary>
    public Guid? IoEntryReferenceId { get; set; }

    /// <summary>Computed horizontal canvas position (Canvas.Left).</summary>
    [ObservableProperty] private double canvasLeft;

    /// <summary>Computed vertical canvas position (Canvas.Top).</summary>
    [ObservableProperty] private double canvasTop;

    /// <summary>
    /// When true the user has dragged this IO point; <see cref="ManualOffsetX"/>/<see cref="ManualOffsetY"/>
    /// are then added on top of the auto-layout anchor so the symbol still tracks its device when moved.
    /// </summary>
    [ObservableProperty] private bool hasManualPosition;

    /// <summary>Manual horizontal offset relative to the auto-computed anchor position.</summary>
    [ObservableProperty] private double manualOffsetX;

    /// <summary>Manual vertical offset relative to the auto-computed anchor position.</summary>
    [ObservableProperty] private double manualOffsetY;

    // Leader/connector line from the symbol to the device it belongs to (P&I style).
    /// <summary>Start X of the connector line (symbol side).</summary>
    [ObservableProperty] private double connectorX1;
    /// <summary>Start Y of the connector line (symbol side).</summary>
    [ObservableProperty] private double connectorY1;
    /// <summary>End X of the connector line (device side).</summary>
    [ObservableProperty] private double connectorX2;
    /// <summary>End Y of the connector line (device side).</summary>
    [ObservableProperty] private double connectorY2;

    /// <summary>Short symbol label rendered inside the IO point box (e.g. "T", "rF", "dP").</summary>
    public string Symbol => GetSymbol(Type);

    /// <summary>True for measurement sensors that should be placed on the duct line (P&amp;I style).</summary>
    public bool IsSensor => IsSensorType(Type);

    /// <summary>
    /// True for air-state DUCT sensors that sit on the line OUTSIDE the device housing and are
    /// decoupled from the apparatus (temperature, humidity, airflow, duct pressure, air-quality, frost,
    /// thermostats/hygrostat — incl. outdoor/room). Device-specific monitors (differential-pressure
    /// /rotation-speed/flow switches at filter/fan/rotor) are NOT duct sensors — they stay
    /// AT their apparatus and follow it.
    /// </summary>
    public bool IsDuctSensor => IsDuctSensorType(Type);

    /// <summary>
    /// True for allgemeine DDC-/Schaltschrank-Funktionen (Freigabe, Betriebsmeldung, Störung,
    /// Frequenzumformer, Schaltuhr). Diese gehören NICHT als Feld-IO an den Apparat, sondern in
    /// den Schaltschrank (vom Schema-Canvas ausgeblendet, nur IO-Liste + DXF-Schaltschrank).
    /// </summary>
    public bool IsSchaltschrankFunktion => IsSchaltschrankFunktionType(Type);

    /// <summary>Klassifiziert einen IO-Typ als allgemeine Schaltschrank-Funktion.</summary>
    public static bool IsSchaltschrankFunktionType(IoPointType type) => type is
        IoPointType.FanEnable or
        IoPointType.FanFault or
        IoPointType.OperatingIndicator or
        IoPointType.FrequencyConverter or
        IoPointType.TimeSwitch;

    /// <summary>Classifies a sensor as an air-state duct sensor (placed outside the housing).</summary>
    public static bool IsDuctSensorType(IoPointType type) => type is
        IoPointType.TemperatureSensor or
        IoPointType.HumiditySensor or
        IoPointType.PressureSensor or
        IoPointType.AirflowSensor or
        IoPointType.OutdoorTemperatureSensor or
        IoPointType.RoomTemperatureSensor or
        IoPointType.AirQualitySensor or
        IoPointType.FrostProtectionThermostat or
        IoPointType.Thermostat or
        IoPointType.RoomThermostat or
        IoPointType.Hygrostat;

    /// <summary>
    /// True when this IO type has its own symbol glyph (Fühler/Wächter/Antrieb). Digital
    /// functions without a glyph (Freigabe/Störung/Betriebsmeldung/Endschalter/BSK-Rückmeldung)
    /// keep the box-with-abbreviation rendering.
    /// </summary>
    public bool HasSchemaSymbol => HvacSymbolGeometry.GetIoSymbol(Type, SignalType) is not null;

    /// <summary>Render footprint width of the IO mark (symbol glyphs are larger than the abbreviation box).</summary>
    public double RenderWidth => IsSpanning ? SpanWidth : (HasSchemaSymbol ? (IsSensor ? SensorDiameter : 26) : SymbolWidth);

    /// <summary>Render footprint height of the IO mark. Sensor glyphs need room for the bubble + measurement stem.</summary>
    public double RenderHeight => IsSpanning ? SpanHeight : (HasSchemaSymbol ? (IsSensor ? FuehlerHoehe + _stielZusatz : 32) : SymbolHeight);

    /// <summary>
    /// True for a Differenzdruckwächter, der fix ÜBER seinem Apparat (Ventilator/Filter) sitzt und
    /// mit zwei Schenkeln UM ihn herum bis auf die Spurlinie reicht. Das Symbol wird dann gespreizt
    /// (<see cref="SpanningSymbol"/>) in eine breite Footprint (<see cref="SpanWidth"/>×
    /// <see cref="SpanHeight"/>) gerendert und ist nicht interaktiv (fix).
    /// </summary>
    public bool IsSpanning { get; private set; }

    /// <summary>Footprint-Breite des gespreizten Δp-Wächters (Apparatbreite + Überstand je Seite).</summary>
    public double SpanWidth { get; private set; }

    /// <summary>Footprint-Höhe des gespreizten Δp-Wächters (Kasten oben bis Spurlinie unten).</summary>
    public double SpanHeight { get; private set; }

    private double? _schenkelRechts;

    /// <summary>
    /// Gespreizte ∏-Symbolgeometrie für den fixen Δp-Wächter über Ventilator/Filter (nicht-uniform,
    /// randbündig), oder <c>null</c> wenn dieser Punkt nicht spreizt. Wird im XAML an
    /// <c>HvacSymbolControl.Symbol</c> gebunden (Vorrang vor der Typ-Auflösung) und vom DXF-Export genutzt.
    /// </summary>
    public HvacSymbolData? SpanningSymbol => IsSpanning
        ? HvacSchemaSymbols.DifferenzdruckwaechterSpannend(SpanWidth, SpanHeight, _schenkelRechts)
        : null;

    /// <summary>
    /// Aktiviert/deaktiviert den Spreiz-Modus und setzt die Footprint-Maße. Wird von der
    /// Platzierung (<c>SchemaViewModel</c>) gesetzt; nicht persistiert (beim Laden neu berechnet).
    /// </summary>
    /// <param name="schenkelRechts">Länge des rechten Schenkels, falls er kürzer ist als der linke.</param>
    internal void SetSpanning(bool spanning, double width = 0, double height = 0, double? schenkelRechts = null)
    {
        if (IsSpanning == spanning && SpanWidth == width && SpanHeight == height
            && _schenkelRechts == schenkelRechts) return;
        _schenkelRechts = schenkelRechts;
        IsSpanning = spanning;
        SpanWidth = width;
        SpanHeight = height;
        OnPropertyChanged(nameof(IsSpanning));
        OnPropertyChanged(nameof(SpanWidth));
        OnPropertyChanged(nameof(SpanHeight));
        OnPropertyChanged(nameof(SpanningSymbol));
        OnPropertyChanged(nameof(SonderSymbol));
        OnPropertyChanged(nameof(RenderWidth));
        OnPropertyChanged(nameof(RenderHeight));
    }

    /// <summary>
    /// Die tatsächlich zu rendernde Symbolgeometrie: die gespreizte ∏-Variante wenn aktiv, sonst
    /// das normale Symbol aus <see cref="HvacSymbolGeometry.GetIoSymbol"/> (oder <c>null</c> für
    /// glyphlose Digital-Funktionen). Geteilt von Bildschirm-Anschlussanker und DXF-Export.
    /// </summary>
    public HvacSymbolData? GetRenderSymbol()
        => SonderSymbol ?? HvacSymbolGeometry.GetIoSymbol(Type, SignalType);

    /// <summary>
    /// Der Fühler sitzt an seinem Apparat statt im Kanal – für wasserseitige Fühler, die nicht im
    /// Luftstrom messen. Von der Platzierung gesetzt, nicht gespeichert.
    /// </summary>
    public bool AmApparat { get; private set; }

    /// <summary>Hängt unter dem Apparat: Kopf unten, Messstiel nach oben.</summary>
    public bool StielOben { get; private set; }

    private double _stielZusatz; // verlängerter Stiel des stehenden Fühlers, in Canvas-Einheiten

    private const double FuehlerHoehe = 44;

    /// <summary>
    /// Symbol, das der Typ-Auflösung vorgeht: der gespreizte Δp-Wächter oder der Fühler am
    /// Apparat; sonst <c>null</c>. Im XAML an <c>HvacSymbolControl.Symbol</c> gebunden.
    /// </summary>
    public HvacSymbolData? SonderSymbol => SpanningSymbol
        ?? (AmApparat
            ? HvacSymbolGeometry.GetIoSymbolAmApparat(Type, StielOben,
                HvacSchemaSymbols.KanalfuehlerHoehe * (FuehlerHoehe + _stielZusatz) / FuehlerHoehe)
            : null);

    private void SetAmApparat(bool amApparat, bool stielOben = false, double stielZusatz = 0)
    {
        if (AmApparat == amApparat && StielOben == stielOben && _stielZusatz == stielZusatz) return;
        AmApparat = amApparat;
        StielOben = stielOben;
        _stielZusatz = stielZusatz;
        OnPropertyChanged(nameof(AmApparat));
        OnPropertyChanged(nameof(StielOben));
        OnPropertyChanged(nameof(SonderSymbol));
        OnPropertyChanged(nameof(RenderHeight));
    }

    /// <summary>
    /// Setzt einen Fühler an einen Apparat: Der Messstiel beginnt an dessen Kante bei
    /// (<paramref name="x"/>, <paramref name="kante"/>). Ein manueller Drag-Offset bleibt erhalten.
    /// </summary>
    /// <param name="unten">
    /// <c>true</c>: hängt unter der Unterkante, Kopf unten. <c>false</c>: steht auf der Oberkante.
    /// </param>
    /// <param name="kopfUeber">
    /// Stehend: Höhe, über der der Kopf liegen muss, weil darunter andere Symbole stehen; der Stiel
    /// wird dafür verlängert.
    /// </param>
    internal void PlaceAtDevice(double x, double kante, bool unten, double? kopfUeber = null)
    {
        double zusatz = unten || kopfUeber is null
            ? 0
            : Math.Max(0, Math.Ceiling(kante - kopfUeber.Value + SensorDiameter - FuehlerHoehe));
        SetAmApparat(true, stielOben: unten, zusatz);

        CanvasLeft = x - RenderWidth / 2.0 + (HasManualPosition ? ManualOffsetX : 0);
        CanvasTop = (unten ? kante : kante - RenderHeight) + (HasManualPosition ? ManualOffsetY : 0);
        ClearConnector();
    }

    /// <summary>Static helper to classify an IoPointType as sensor vs. function/actuator.</summary>
    public static bool IsSensorType(IoPointType type) => type is
        IoPointType.TemperatureSensor or
        IoPointType.HumiditySensor or
        IoPointType.PressureSensor or
        IoPointType.DifferentialPressureSensor or
        IoPointType.FrostProtectionThermostat or
        IoPointType.AirflowSensor or
        // Erweiterte Mess-/Wächter-Typen sitzen ebenfalls auf der Kanallinie
        IoPointType.OutdoorTemperatureSensor or
        IoPointType.RoomTemperatureSensor or
        IoPointType.AirQualitySensor or
        IoPointType.RotationSpeedSensor or
        IoPointType.Thermostat or
        IoPointType.RoomThermostat or
        IoPointType.Hygrostat or
        IoPointType.DifferentialPressureSwitch or
        IoPointType.RotationSpeedSwitch or
        IoPointType.FlowSwitch;

    partial void OnTypeChanged(IoPointType value)
    {
        OnPropertyChanged(nameof(Symbol));
        OnPropertyChanged(nameof(IsSensor));
        OnPropertyChanged(nameof(IsDuctSensor));
        OnPropertyChanged(nameof(IsSchaltschrankFunktion));
        OnPropertyChanged(nameof(HasSchemaSymbol));
        OnPropertyChanged(nameof(SonderSymbol));
        OnPropertyChanged(nameof(RenderWidth));
        OnPropertyChanged(nameof(RenderHeight));
    }

    partial void OnSignalTypeChanged(string value)
    {
        // Aktor-Variante (AO→stetig, DO→1/0) hängt am Signaltyp → Symbol neu zeichnen.
        OnPropertyChanged(nameof(HasSchemaSymbol));
    }

    /// <summary>Returns the short symbol string for a given <see cref="IoPointType"/>.</summary>
    public static string GetSymbol(IoPointType type) => type switch
    {
        IoPointType.TemperatureSensor           => "T",
        IoPointType.HumiditySensor              => "rF",
        IoPointType.PressureSensor              => "P",
        IoPointType.DifferentialPressureSensor  => "dP",
        IoPointType.ValveActuator               => "V",
        IoPointType.DamperActuator              => "K",
        IoPointType.FrostProtectionThermostat   => "FS",
        IoPointType.AirflowSensor               => "Q",
        IoPointType.FanEnable                   => "EA",
        IoPointType.FanFault                    => "SF",
        IoPointType.OperatingIndicator          => "BM",
        IoPointType.EndSwitch                   => "ES",
        IoPointType.FireDamperFeedback          => "BS",
        IoPointType.OutdoorTemperatureSensor    => "AT",
        IoPointType.RoomTemperatureSensor       => "RT",
        IoPointType.AirQualitySensor            => "Q",
        IoPointType.RotationSpeedSensor         => "n",
        IoPointType.Thermostat                  => "T",
        IoPointType.RoomThermostat              => "RT",
        IoPointType.Hygrostat                   => "r.F.",
        IoPointType.DifferentialPressureSwitch  => "Δp",
        IoPointType.RotationSpeedSwitch         => "n",
        IoPointType.FlowSwitch                  => "Sw",
        IoPointType.SetpointAdjuster            => "W",
        IoPointType.FrequencyConverter          => "Fu",
        IoPointType.TimeSwitch                  => "Uhr",
        IoPointType.RepairSwitch                => "REV",
        IoPointType.PresenceDetector            => "PM",
        IoPointType.SmokeDetector               => "RM",
        IoPointType.EcDriveSetpoint             => "EC",
        _                                       => "?"
    };

    /// <summary>
    /// Recomputes <see cref="CanvasLeft"/> and <see cref="CanvasTop"/> from the given device
    /// position, placement, and stack index (0-based index within the group of IO points with
    /// the same device and placement).
    /// </summary>
    /// <param name="anhebung">Zusätzlicher Abstand nach oben (Platz für den Δp-Wächter im Stapel).</param>
    internal void UpdatePosition(DeviceViewModel device, int stackIndex, double anhebung = 0)
    {
        var (left, top) = ComputePosition(device, Placement, stackIndex, IsSensor, RenderWidth, RenderHeight);
        top -= anhebung;

        // A manually dragged point keeps its offset relative to the auto anchor, so it still
        // follows the device when the device is moved.
        if (HasManualPosition)
        {
            left += ManualOffsetX;
            top  += ManualOffsetY;
        }

        CanvasLeft = left;
        CanvasTop = top;

        UpdateConnector(device);
    }

    /// <summary>
    /// Platziert einen Fühler direkt auf der Kanallinie (Spur) bei <paramref name="centerX"/> /
    /// <paramref name="trackY"/> — UNABHÄNGIG vom Apparat (Fühler folgen dem Apparat nicht mehr).
    /// Der „Prozessabgriff" ist die Spurlinie selbst; ein manueller Drag-Offset bleibt erhalten.
    /// </summary>
    internal void PlaceOnDuct(double centerX, double trackY)
    {
        SetAmApparat(false);
        double w = RenderWidth;
        double h = RenderHeight;

        // Fühler sitzt OBERHALB der Spur, die Mess-Spitze (Footprint-Unterkante) endet AUF der Linie
        // — kein durch die Spur durchhängender Stiel.
        double left = centerX - w / 2.0;
        double top = trackY - h;

        if (HasManualPosition)
        {
            left += ManualOffsetX;
            top += ManualOffsetY;
        }

        CanvasLeft = left;
        CanvasTop = top;

        // Der Stiel reicht selbst bis auf die Spur → kein separater Connector (0-lang, unsichtbar).
        double cx = CanvasLeft + w / 2.0;
        ConnectorX1 = ConnectorX2 = cx;
        ConnectorY1 = ConnectorY2 = trackY;
    }

    /// <summary>
    /// Rückt einen über seinem Apparat stehenden Punkt seitlich, bis seine Wirklinie auf
    /// <paramref name="x"/> steht, und führt sie senkrecht bis <paramref name="zielY"/>.
    /// </summary>
    internal void RichteWirklinieAus(double x, double zielY)
    {
        CanvasLeft += x - ConnectionAnchor().X;
        ConnectorX1 = ConnectorX2 = x;
        ConnectorY1 = CanvasTop + RenderHeight;
        ConnectorY2 = zielY;
    }

    /// <summary>
    /// Stellt einen Antrieb mit der Unterkante seiner Wirklinie auf (<paramref name="x"/>,
    /// <paramref name="y"/>) – für Antriebe, die zu keinem Apparat gehören (Wärmerückgewinnung).
    /// Eine von Hand gesetzte Lage bleibt; die Anschlusslinie führt immer zum Ziel.
    /// </summary>
    internal void PlaceActuator(double x, double y, System.Windows.Point ziel)
    {
        CanvasLeft = HasManualPosition ? ManualOffsetX : x - RenderWidth / 2.0;
        CanvasTop = HasManualPosition ? ManualOffsetY : y - RenderHeight;

        // Die Wirklinie liegt unter dem Kopf, nicht in der Mitte der Box (daneben steht «Stetig»).
        double achse = ConnectionAnchor().X;
        if (!HasManualPosition)
        {
            CanvasLeft += x - achse;
            achse = x;
        }

        ConnectorX1 = achse;
        ConnectorY1 = CanvasTop + RenderHeight;
        ConnectorX2 = ziel.X;
        ConnectorY2 = ziel.Y;
    }

    /// <summary>
    /// Kanvas-Anschlusspunkt für Verbindungs-/Signallinien (Schaltschrank, Regelkreise): die Mitte
    /// des Symbol-„Kopfes" — beim Fühler der Bubble-Kreis (oben), beim Motor der Kreis im Viereck,
    /// beim Wächter das obere Kästchen —, NICHT der untere Stiel/Strich. Fällt auf die Footprint-
    /// Mitte zurück, wenn der IO-Typ kein eigenes Symbol hat (Box + Kürzel).
    /// </summary>
    public (double X, double Y) ConnectionAnchor()
    {
        var symbol = GetRenderSymbol();
        if (symbol is null)
            return (CanvasLeft + RenderWidth / 2.0, CanvasTop + RenderHeight / 2.0);

        var p = HvacSymbolRenderer.TransformMarkerAnchor(
            symbol, new System.Windows.Rect(CanvasLeft, CanvasTop, RenderWidth, RenderHeight));
        return (p.X, p.Y);
    }

    /// <summary>
    /// Horizontaler Radius des Symbol-„Kopfes" (Fühler-/Motorkreis bzw. Wächter-Kasten) in Canvas-
    /// Einheiten — für das Andocken von Verbindungs-/Signallinien an die AUSSENKANTE.
    /// </summary>
    public double HeadRadiusX()
    {
        var symbol = GetRenderSymbol();
        if (symbol is null) return 6.0;
        var (_, r) = HvacSymbolRenderer.TransformMarkerHead(
            symbol, new System.Windows.Rect(CanvasLeft, CanvasTop, RenderWidth, RenderHeight));
        return r;
    }

    /// <summary>
    /// Anschluss-Stub einer MSRL-Linie am Symbol: die Linie dockt an die AUSSENKANTE des Kopfes an
    /// (<paramref name="Edge"/>) und macht einen kurzen waagrechten Versatz nach aussen
    /// (<paramref name="Lead"/>), bevor sie weiterführt — so liegt der senkrechte Teil NEBEN dem
    /// Fühlerstiel (verdeckt ihn nicht). Die Seite (links/rechts) zeigt zu <paramref name="towardX"/>.
    /// </summary>
    public (System.Windows.Point Edge, System.Windows.Point Lead) ConnectionLeadOut(double towardX)
    {
        var (cx, cy) = ConnectionAnchor();
        double r = HeadRadiusX();
        const double jog = 7.0;
        double sign = towardX >= cx ? 1.0 : -1.0;
        return (
            new System.Windows.Point(cx + sign * r, cy),
            new System.Windows.Point(cx + sign * (r + jog), cy));
    }

    /// <summary>
    /// Setzt die Leader-/Connector-Linie auf Länge 0 (unsichtbar) — für den gespreizten Δp-Wächter,
    /// dessen eigene Schenkel bereits den Apparat umschliessen (kein separater Abgriff nötig).
    /// </summary>
    internal void ClearConnector()
    {
        double cx = CanvasLeft + RenderWidth / 2.0;
        double cy = CanvasTop + RenderHeight / 2.0;
        ConnectorX1 = ConnectorX2 = cx;
        ConnectorY1 = ConnectorY2 = cy;
    }

    /// <summary>
    /// Recomputes the leader/connector line from the current symbol position to the anchor point
    /// on the attached device. Sensors get a vertical "process tap" down to the duct/track line;
    /// functions/actuators connect to the nearest device edge for their placement. The line is
    /// rendered behind the symbol, so a near-zero length (inline sensor) shows nothing.
    /// </summary>
    internal void UpdateConnector(DeviceViewModel device)
    {
        double w = RenderWidth;
        double h = RenderHeight;
        double cx = CanvasLeft + w / 2.0;
        double cy = CanvasTop + h / 2.0;

        double ax, ay; // device-side anchor
        if (IsSensor)
        {
            ax = cx;
            ay = device.Y + device.Height / 2.0;
        }
        else
        {
            switch (Placement)
            {
                case IoPlacement.Above:
                    ax = device.X + device.Width / 2.0; ay = device.Y; break;
                case IoPlacement.Below:
                    ax = device.X + device.Width / 2.0; ay = device.Y + device.Height; break;
                case IoPlacement.BeforeDevice:
                    ax = device.X; ay = device.Y + device.Height / 2.0; break;
                case IoPlacement.AfterDevice:
                    ax = device.X + device.Width; ay = device.Y + device.Height / 2.0; break;
                default: // OnDevice → no visible connector
                    ax = cx; ay = cy; break;
            }
        }

        ConnectorX1 = cx;
        ConnectorY1 = cy;
        ConnectorX2 = ax;
        ConnectorY2 = ay;
    }

    /// <summary>
    /// Computes the canvas (left, top) coordinates for an IO point at the given placement
    /// and stack index relative to a device.
    /// Sensors are placed on the duct track line (centered at device Y midpoint).
    /// Functions/actuators are placed above/below the device block.
    /// </summary>
    public static (double Left, double Top) ComputePosition(
        DeviceViewModel device, IoPlacement placement, int stackIndex, bool isSensor = false,
        double w = SymbolWidth, double h = SymbolHeight)
    {
        if (isSensor)
            return ComputeSensorPosition(device, placement, stackIndex, w, h);

        return placement switch
        {
            IoPlacement.Above => (
                device.X + device.Width / 2 - w / 2,
                device.Y - (stackIndex + 1) * (h + Gap)
            ),
            IoPlacement.Below => (
                device.X + device.Width / 2 - w / 2,
                device.Y + device.Height + Gap + stackIndex * (h + Gap)
            ),
            IoPlacement.BeforeDevice => (
                device.X - w - Gap,
                device.Y + stackIndex * (h + Gap)
            ),
            IoPlacement.AfterDevice => (
                device.X + device.Width + Gap,
                device.Y + stackIndex * (h + Gap)
            ),
            IoPlacement.OnDevice => (
                device.X + device.Width / 2 - w / 2,
                device.Y + device.Height / 2 - h / 2
            ),
            _ => (device.X, device.Y)
        };
    }

    /// <summary>
    /// Computes canvas position for a sensor placed on the duct track line.
    /// The sensor circle is centered vertically on the track line (device center Y).
    /// Horizontally: before or after the device, stacked if multiple.
    /// </summary>
    private static (double Left, double Top) ComputeSensorPosition(
        DeviceViewModel device, IoPlacement placement, int stackIndex, double w, double h)
    {
        var trackY = device.Y + device.Height / 2.0;
        var d = SensorDiameter; // horizontaler Abstand/Stapelung bleibt fühlerbreit (stabile Layouts)

        return placement switch
        {
            IoPlacement.BeforeDevice => (
                device.X - w - Gap - stackIndex * (d + Gap),
                trackY - h / 2.0
            ),
            // AfterDevice is the default for sensors; also used as fallback for Above/Below/OnDevice
            _ => (
                device.X + device.Width + Gap + stackIndex * (d + Gap),
                trackY - h / 2.0
            ),
        };
    }
}
