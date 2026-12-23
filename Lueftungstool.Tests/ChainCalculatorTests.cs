using Lueftungstool.Core.Calculation;
using Lueftungstool.Core.Psychrometrics;
using CoreApparatTyp = Lueftungstool.Core.Domain.ApparatTyp;
using CoreMedium = Lueftungstool.Core.Domain.Medium;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for <see cref="ChainCalculator"/>.
/// Covers device ordering, state propagation, result aggregation, and inactive device handling.
/// </summary>
public class ChainCalculatorTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    // ChainCalculator normalizes the start state via ClampState, so test states must
    // be physically consistent (Rh/H derived from T/x) for equality assertions to hold.
    private static AirState MakeState(double t = 20.0) =>
        Consistent(t, 7.2);

    private static AirState Consistent(double t, double x) =>
        Psychrometrics.ClampState(new AirState(t, 0.0, x, 0.0, 0.0), 0.0);

    private static DeviceSpec MakeDevice(int id, double x, bool isActive = true) =>
        new DeviceSpec(
            Id: id,
            Name: $"Device-{id}",
            Typ: CoreApparatTyp.Filter,
            Medium: CoreMedium.Zuluft,
            X: x,
            Width: 100.0,
            IsActive: isActive,
            IncludePressure: false,
            LinkId: null,
            Params: new Dictionary<string, string>());

    private static ChainCalculationRequest MakeRequest(
        AirState? startState = null,
        IReadOnlyList<DeviceSpec>? devices = null) =>
        new ChainCalculationRequest(
            Medium: CoreMedium.Zuluft,
            StartState: startState ?? MakeState(),
            Height_m: 0.0,
            Devices: devices ?? Array.Empty<DeviceSpec>());

    // ── Null validation ───────────────────────────────────────────────────────

    [Fact]
    public void Calculate_NullRequest_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ChainCalculator.Calculate(null!));
    }

    // ── Empty chain ───────────────────────────────────────────────────────────

    [Fact]
    public void EmptyChain_ReturnsStartStateUnchanged()
    {
        var start = MakeState(22.0);
        var request = MakeRequest(startState: start, devices: Array.Empty<DeviceSpec>());

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(start, result.OutletState);
        Assert.Empty(result.Steps);
        Assert.Equal(0.0, result.SumLossPa);
        Assert.Equal(0.0, result.SumFanPa);
    }

    // ── Single device ─────────────────────────────────────────────────────────

    [Fact]
    public void SingleDevice_CreatesOneStep()
    {
        var device = MakeDevice(1, x: 100.0);
        var request = MakeRequest(devices: new[] { device });

        var result = ChainCalculator.Calculate(request);

        Assert.Single(result.Steps);
        Assert.Equal(device.Id, result.Steps[0].DeviceId);
    }

    // ── Ordering by X ─────────────────────────────────────────────────────────

    [Fact]
    public void ThreeDevices_OrderedByX_Ascending()
    {
        var d1 = MakeDevice(id: 1, x: 300.0);
        var d2 = MakeDevice(id: 2, x: 100.0);
        var d3 = MakeDevice(id: 3, x: 200.0);
        var request = MakeRequest(devices: new[] { d1, d2, d3 });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(3, result.Steps.Count);
        Assert.Equal(d2.Id, result.Steps[0].DeviceId); // x=100 first
        Assert.Equal(d3.Id, result.Steps[1].DeviceId); // x=200 second
        Assert.Equal(d1.Id, result.Steps[2].DeviceId); // x=300 third
    }

    // ── Deterministic ordering when X is equal ────────────────────────────────

    [Fact]
    public void EqualX_OrderedById_Ascending()
    {
        var d1 = MakeDevice(id: 3, x: 100.0);
        var d2 = MakeDevice(id: 1, x: 100.0);
        var d3 = MakeDevice(id: 2, x: 100.0);
        var request = MakeRequest(devices: new[] { d1, d2, d3 });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(3, result.Steps.Count);
        Assert.Equal(1, result.Steps[0].DeviceId);
        Assert.Equal(2, result.Steps[1].DeviceId);
        Assert.Equal(3, result.Steps[2].DeviceId);
    }

    // ── Saisonal inaktive Apparate: Luftzustand bleibt, Druckverlust zählt ──────────────

    [Fact]
    public void InactiveDevice_PassesTheAirUnchanged()
    {
        var active = MakeDevice(id: 1, x: 100.0, isActive: true);
        var inactive = MakeDevice(id: 2, x: 200.0, isActive: false);
        var request = MakeRequest(devices: new[] { active, inactive });

        var result = ChainCalculator.Calculate(request);

        // Der inaktive Apparat steht weiter in der Kette, ändert die Luft aber nicht
        Assert.Equal(2, result.Steps.Count);
        Assert.True(result.Steps[0].IsActive);
        Assert.False(result.Steps[1].IsActive);
        Assert.Equal(inactive.Id, result.Steps[1].DeviceId);
        Assert.Equal(result.Steps[1].Inlet, result.Steps[1].Outlet);
    }

    [Fact]
    public void AllInactiveDevices_ReturnsStartStateUnchanged()
    {
        var d1 = MakeDevice(id: 1, x: 100.0, isActive: false);
        var d2 = MakeDevice(id: 2, x: 200.0, isActive: false);
        var start = MakeState(18.0);
        var request = MakeRequest(startState: start, devices: new[] { d1, d2 });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(start, result.OutletState);
        Assert.All(result.Steps, s => Assert.False(s.IsActive));
    }

    // ── State propagation ─────────────────────────────────────────────────────

    [Fact]
    public void StatePropagation_InletOfEachStepEqualsOutletOfPrevious()
    {
        var d1 = MakeDevice(id: 1, x: 100.0);
        var d2 = MakeDevice(id: 2, x: 200.0);
        var d3 = MakeDevice(id: 3, x: 300.0);
        var request = MakeRequest(devices: new[] { d1, d2, d3 });

        var result = ChainCalculator.Calculate(request);

        // outlet of step N == inlet of step N+1
        Assert.Equal(result.Steps[0].Outlet, result.Steps[1].Inlet);
        Assert.Equal(result.Steps[1].Outlet, result.Steps[2].Inlet);
    }

    [Fact]
    public void OutletState_EqualsLastStepOutlet()
    {
        var d1 = MakeDevice(id: 1, x: 100.0);
        var d2 = MakeDevice(id: 2, x: 200.0);
        var request = MakeRequest(devices: new[] { d1, d2 });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(result.Steps[^1].Outlet, result.OutletState);
    }

    // ── Pressure aggregation ──────────────────────────────────────────────────

    [Fact]
    public void SumLossPa_IsSumOfStepDpLoss()
    {
        var devices = new[]
        {
            MakeDevice(id: 1, x: 100.0),
            MakeDevice(id: 2, x: 200.0),
        };
        var request = MakeRequest(devices: devices);

        var result = ChainCalculator.Calculate(request);

        var expected = result.Steps.Sum(s => s.DpLossPa);
        Assert.Equal(expected, result.SumLossPa);
    }

    [Fact]
    public void SumFanPa_IsSumOfStepDpFan()
    {
        var devices = new[]
        {
            MakeDevice(id: 1, x: 100.0),
            MakeDevice(id: 2, x: 200.0),
        };
        var request = MakeRequest(devices: devices);

        var result = ChainCalculator.Calculate(request);

        var expected = result.Steps.Sum(s => s.DpFanPa);
        Assert.Equal(expected, result.SumFanPa);
    }

    // ── Null devices list ─────────────────────────────────────────────────────

    [Fact]
    public void NullDevicesList_ReturnsStartStateUnchanged()
    {
        var start = MakeState(25.0);
        var request = new ChainCalculationRequest(
            Medium: CoreMedium.Zuluft,
            StartState: start,
            Height_m: 0.0,
            Devices: null!);

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(start, result.OutletState);
        Assert.Empty(result.Steps);
    }

    // ── Apparatus Physics Integration Tests ──────────────────────────────────

    [Fact]
    public void ChainWithCooler_AppliesCoolingPhysics()
    {
        var inlet = new AirState(30.0, 60.0, 16.0, 78.0, 1013.25);
        var cooler = new DeviceSpec(
            Id: 1,
            Name: "Cooler-1",
            Typ: CoreApparatTyp.Luftkuehler,
            Medium: CoreMedium.Zuluft,
            X: 100.0,
            Width: 100.0,
            IsActive: true,
            IncludePressure: true,
            LinkId: null,
            Params: new Dictionary<string, string>
            {
                ["t_surface"] = "10.0",
                ["eps"] = "65.0",
                ["dp_Pa"] = "150"
            });

        var request = new ChainCalculationRequest(
            Medium: CoreMedium.Zuluft,
            StartState: inlet,
            Height_m: 0.0,
            Devices: new[] { cooler });

        var result = ChainCalculator.Calculate(request);

        Assert.Single(result.Steps);
        var step = result.Steps[0];

        // Verify cooling occurred
        Assert.True(step.Outlet.T_C < inlet.T_C,
            "Cooler should reduce temperature");

        // Verify pressure loss recorded
        Assert.Equal(150.0, step.DpLossPa);
        Assert.Equal(150.0, result.SumLossPa);
    }

    [Fact]
    public void ChainWithHeater_AppliesHeatingPhysics()
    {
        var inlet = new AirState(15.0, 70.0, 7.5, 34.0, 1013.25);
        var heater = new DeviceSpec(
            Id: 2,
            Name: "Heater-1",
            Typ: CoreApparatTyp.Lufterhitzer,
            Medium: CoreMedium.Zuluft,
            X: 200.0,
            Width: 100.0,
            IsActive: true,
            IncludePressure: true,
            LinkId: null,
            Params: new Dictionary<string, string>
            {
                ["t_out"] = "28.0",
                ["dp_Pa"] = "80"
            });

        var request = new ChainCalculationRequest(
            Medium: CoreMedium.Zuluft,
            StartState: inlet,
            Height_m: 0.0,
            Devices: new[] { heater });

        var result = ChainCalculator.Calculate(request);

        Assert.Single(result.Steps);
        var step = result.Steps[0];

        // Verify heating occurred
        Assert.True(step.Outlet.T_C > inlet.T_C,
            "Heater should increase temperature");
        Assert.Equal(28.0, step.Outlet.T_C, precision: 1);

        // Verify absolute humidity unchanged
        Assert.Equal(inlet.X_gPerKg, step.Outlet.X_gPerKg, precision: 2);

        // Verify pressure loss recorded
        Assert.Equal(80.0, step.DpLossPa);
    }

    [Fact]
    public void ChainWithFan_AppliesFanPhysics()
    {
        var inlet = new AirState(20.0, 50.0, 7.3, 38.2, 1013.25);
        var fan = new DeviceSpec(
            Id: 3,
            Name: "Fan-1",
            Typ: CoreApparatTyp.Ventilator,
            Medium: CoreMedium.Zuluft,
            X: 300.0,
            Width: 100.0,
            IsActive: true,
            IncludePressure: true,
            LinkId: null,
            Params: new Dictionary<string, string>
            {
                ["dp_Pa"] = "500",
                ["eta"] = "70"
            });

        var request = new ChainCalculationRequest(
            Medium: CoreMedium.Zuluft,
            StartState: inlet,
            Height_m: 0.0,
            Devices: new[] { fan });

        var result = ChainCalculator.Calculate(request);

        Assert.Single(result.Steps);
        var step = result.Steps[0];

        // Verify fan work causes slight temperature increase
        Assert.True(step.Outlet.T_C >= inlet.T_C,
            "Fan work should maintain or increase temperature");

        // Verify fan pressure is positive (not loss)
        Assert.Equal(500.0, step.DpFanPa);
        Assert.Equal(0.0, step.DpLossPa);
        Assert.Equal(500.0, result.SumFanPa);
    }

    [Fact]
    public void ChainWithHumidifier_AppliesHumidificationPhysics()
    {
        var inlet = new AirState(24.0, 40.0, 7.2, 42.0, 1013.25);
        var humidifier = new DeviceSpec(
            Id: 4,
            Name: "Humidifier-1",
            Typ: CoreApparatTyp.Befeuchter,
            Medium: CoreMedium.Zuluft,
            X: 400.0,
            Width: 100.0,
            IsActive: true,
            IncludePressure: true,
            LinkId: null,
            Params: new Dictionary<string, string>
            {
                ["hum_mode"] = "Adiabat",
                ["rh_target_pct"] = "70",
                ["dp_Pa"] = "50"
            });

        var request = new ChainCalculationRequest(
            Medium: CoreMedium.Zuluft,
            StartState: inlet,
            Height_m: 0.0,
            Devices: new[] { humidifier });

        var result = ChainCalculator.Calculate(request);

        Assert.Single(result.Steps);
        var step = result.Steps[0];

        // Verify humidification occurred
        Assert.True(step.Outlet.X_gPerKg > inlet.X_gPerKg,
            "Humidifier should increase absolute humidity");
        Assert.True(step.Outlet.Rh_Percent > inlet.Rh_Percent,
            "Humidifier should increase relative humidity");

        // Adiabatic: temperature should decrease
        Assert.True(step.Outlet.T_C < inlet.T_C,
            "Adiabatic humidification should cool");

        // Verify pressure loss
        Assert.Equal(50.0, step.DpLossPa);
    }

    [Fact]
    public void MultiDeviceChain_HeaterThenCooler_AppliesBothInOrder()
    {
        var inlet = new AirState(20.0, 60.0, 8.8, 42.0, 1013.25);

        var heater = new DeviceSpec(
            Id: 1,
            Name: "Heater",
            Typ: CoreApparatTyp.Lufterhitzer,
            Medium: CoreMedium.Zuluft,
            X: 100.0,
            Width: 100.0,
            IsActive: true,
            IncludePressure: false,
            LinkId: null,
            Params: new Dictionary<string, string> { ["t_out"] = "35.0" });

        var cooler = new DeviceSpec(
            Id: 2,
            Name: "Cooler",
            Typ: CoreApparatTyp.Luftkuehler,
            Medium: CoreMedium.Zuluft,
            X: 200.0,
            Width: 100.0,
            IsActive: true,
            IncludePressure: false,
            LinkId: null,
            Params: new Dictionary<string, string>
            {
                ["t_surface"] = "16.0",
                ["eps"] = "60.0"
            });

        var request = new ChainCalculationRequest(
            Medium: CoreMedium.Zuluft,
            StartState: inlet,
            Height_m: 0.0,
            Devices: new[] { heater, cooler });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(2, result.Steps.Count);

        // Step 1: Heater should increase temperature
        var heaterStep = result.Steps[0];
        Assert.True(heaterStep.Outlet.T_C > inlet.T_C,
            "Heater should increase temperature");

        // Step 2: Cooler should reduce temperature
        var coolerStep = result.Steps[1];
        Assert.True(coolerStep.Outlet.T_C < heaterStep.Outlet.T_C,
            "Cooler should reduce temperature");

        // Final outlet should be between original inlet and heated state
        Assert.True(result.OutletState.T_C > inlet.T_C,
            "Net effect should still be warming");
        Assert.True(result.OutletState.T_C < heaterStep.Outlet.T_C,
            "But cooler than heated state");
    }

    [Fact]
    public void ComplexChain_FanHeaterHumidifierCooler_StatePropagatesCorrectly()
    {
        var inlet = Consistent(18.0, 7.2);

        var fan = new DeviceSpec(
            Id: 1, Name: "Fan", Typ: CoreApparatTyp.Ventilator,
            Medium: CoreMedium.Zuluft, X: 100.0, Width: 100.0,
            IsActive: true, IncludePressure: true, LinkId: null,
            Params: new Dictionary<string, string>
            {
                ["dp_Pa"] = "600", ["eta"] = "65"
            });

        var heater = new DeviceSpec(
            Id: 2, Name: "Heater", Typ: CoreApparatTyp.Lufterhitzer,
            Medium: CoreMedium.Zuluft, X: 200.0, Width: 100.0,
            IsActive: true, IncludePressure: true, LinkId: null,
            Params: new Dictionary<string, string>
            {
                ["t_out"] = "32.0", ["dp_Pa"] = "100"
            });

        var humidifier = new DeviceSpec(
            Id: 3, Name: "Humidifier", Typ: CoreApparatTyp.Befeuchter,
            Medium: CoreMedium.Zuluft, X: 300.0, Width: 100.0,
            IsActive: true, IncludePressure: true, LinkId: null,
            Params: new Dictionary<string, string>
            {
                ["hum_mode"] = "Adiabat",
                ["rh_target_pct"] = "65",
                ["dp_Pa"] = "50"
            });

        var cooler = new DeviceSpec(
            Id: 4, Name: "Cooler", Typ: CoreApparatTyp.Luftkuehler,
            Medium: CoreMedium.Zuluft, X: 400.0, Width: 100.0,
            IsActive: true, IncludePressure: true, LinkId: null,
            Params: new Dictionary<string, string>
            {
                ["t_surface"] = "14.0",
                ["eps"] = "70.0",
                ["dp_Pa"] = "200"
            });

        var request = new ChainCalculationRequest(
            Medium: CoreMedium.Zuluft,
            StartState: inlet,
            Height_m: 0.0,
            Devices: new[] { fan, heater, humidifier, cooler });

        var result = ChainCalculator.Calculate(request);

        // Verify all 4 devices were applied
        Assert.Equal(4, result.Steps.Count);

        // Verify state propagation through chain
        Assert.Equal(inlet, result.Steps[0].Inlet);
        Assert.Equal(result.Steps[0].Outlet, result.Steps[1].Inlet);
        Assert.Equal(result.Steps[1].Outlet, result.Steps[2].Inlet);
        Assert.Equal(result.Steps[2].Outlet, result.Steps[3].Inlet);
        Assert.Equal(result.Steps[3].Outlet, result.OutletState);

        // Verify pressure aggregation
        var expectedLoss = 100.0 + 50.0 + 200.0; // heater + humidifier + cooler
        var expectedFan = 600.0; // fan only
        Assert.Equal(expectedLoss, result.SumLossPa);
        Assert.Equal(expectedFan, result.SumFanPa);

        // Verify all states are physically valid
        foreach (var step in result.Steps)
        {
            Assert.True(step.Outlet.T_C > -50 && step.Outlet.T_C < 100,
                $"Temperature {step.Outlet.T_C}°C should be in reasonable range");
            Assert.True(step.Outlet.Rh_Percent >= 0 && step.Outlet.Rh_Percent <= 100,
                $"RH {step.Outlet.Rh_Percent}% should be 0-100");
            Assert.True(step.Outlet.X_gPerKg >= 0,
                $"Humidity {step.Outlet.X_gPerKg} g/kg should be non-negative");
        }
    }

    // ── Medium-aware ordering tests ──────────────────────────────────────────

    [Fact]
    public void SupplyMedium_DevicesOrderedLeftToRight()
    {
        var d1 = new DeviceSpec(1, "Dev1", CoreApparatTyp.Filter, CoreMedium.Zuluft,
            X: 300.0, Width: 100.0, IsActive: true, IncludePressure: false, LinkId: null,
            Params: new Dictionary<string, string>());
        var d2 = new DeviceSpec(2, "Dev2", CoreApparatTyp.Filter, CoreMedium.Zuluft,
            X: 100.0, Width: 100.0, IsActive: true, IncludePressure: false, LinkId: null,
            Params: new Dictionary<string, string>());
        var d3 = new DeviceSpec(3, "Dev3", CoreApparatTyp.Filter, CoreMedium.Zuluft,
            X: 200.0, Width: 100.0, IsActive: true, IncludePressure: false, LinkId: null,
            Params: new Dictionary<string, string>());

        var request = new ChainCalculationRequest(
            CoreMedium.Zuluft,
            MakeState(),
            0.0,
            new[] { d1, d2, d3 });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(3, result.Steps.Count);
        Assert.Equal(2, result.Steps[0].DeviceId); // x=100
        Assert.Equal(3, result.Steps[1].DeviceId); // x=200
        Assert.Equal(1, result.Steps[2].DeviceId); // x=300
    }

    [Fact]
    public void ExhaustMedium_Abluft_DevicesOrderedRightToLeft()
    {
        var d1 = new DeviceSpec(1, "Dev1", CoreApparatTyp.Filter, CoreMedium.Abluft,
            X: 100.0, Width: 100.0, IsActive: true, IncludePressure: false, LinkId: null,
            Params: new Dictionary<string, string>());
        var d2 = new DeviceSpec(2, "Dev2", CoreApparatTyp.Filter, CoreMedium.Abluft,
            X: 300.0, Width: 100.0, IsActive: true, IncludePressure: false, LinkId: null,
            Params: new Dictionary<string, string>());
        var d3 = new DeviceSpec(3, "Dev3", CoreApparatTyp.Filter, CoreMedium.Abluft,
            X: 200.0, Width: 100.0, IsActive: true, IncludePressure: false, LinkId: null,
            Params: new Dictionary<string, string>());

        var request = new ChainCalculationRequest(
            CoreMedium.Abluft,
            MakeState(),
            0.0,
            new[] { d1, d2, d3 });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(3, result.Steps.Count);
        Assert.Equal(2, result.Steps[0].DeviceId); // x=300 (rightmost first)
        Assert.Equal(3, result.Steps[1].DeviceId); // x=200
        Assert.Equal(1, result.Steps[2].DeviceId); // x=100 (leftmost last)
    }

    [Fact]
    public void ExhaustMedium_Fortluft_DevicesOrderedRightToLeft()
    {
        var d1 = new DeviceSpec(1, "Dev1", CoreApparatTyp.Filter, CoreMedium.Fortluft,
            X: 100.0, Width: 100.0, IsActive: true, IncludePressure: false, LinkId: null,
            Params: new Dictionary<string, string>());
        var d2 = new DeviceSpec(2, "Dev2", CoreApparatTyp.Filter, CoreMedium.Fortluft,
            X: 200.0, Width: 100.0, IsActive: true, IncludePressure: false, LinkId: null,
            Params: new Dictionary<string, string>());

        var request = new ChainCalculationRequest(
            CoreMedium.Fortluft,
            MakeState(),
            0.0,
            new[] { d1, d2 });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(2, result.Steps.Count);
        Assert.Equal(2, result.Steps[0].DeviceId); // x=200 (rightmost first)
        Assert.Equal(1, result.Steps[1].DeviceId); // x=100
    }

    // ── Umluft (recirculation) tests ─────────────────────────────────────────

    [Fact]
    public void UmluftAbgriff_StoresStateInResult()
    {
        var inlet = Consistent(22.0, 8.0);

        var tap = new DeviceSpec(
            Id: 1,
            Name: "UML-Tap",
            Typ: CoreApparatTyp.UmluftAbgriff,
            Medium: CoreMedium.Abluft,
            X: 200.0,
            Width: 100.0,
            IsActive: true,
            IncludePressure: false,
            LinkId: "UML1",
            Params: new Dictionary<string, string>());

        var request = new ChainCalculationRequest(
            CoreMedium.Abluft,
            inlet,
            0.0,
            new[] { tap });

        var result = ChainCalculator.Calculate(request);

        Assert.Single(result.Steps);
        var step = result.Steps[0];

        // Tap should not change state
        Assert.Equal(inlet, step.Inlet);
        Assert.Equal(inlet, step.Outlet);
        Assert.Equal("Umluft tap (state stored)", step.Note);

        // TapStates must be returned in the result for cross-chain propagation
        Assert.NotNull(result.TapStates);
        Assert.True(result.TapStates.ContainsKey("UML1"));
        Assert.Equal(inlet, result.TapStates["UML1"]);
    }

    [Fact]
    public void Mischbox_WithAvailableTap_MixesStates()
    {
        var zulInlet = new AirState(10.0, 80.0, 6.0, 25.0, 1013.25);
        var ablTap = new AirState(22.0, 50.0, 8.0, 42.0, 1013.25);

        var mixbox = new DeviceSpec(
            Id: 2,
            Name: "Mischbox",
            Typ: CoreApparatTyp.Mischbox,
            Medium: CoreMedium.Zuluft,
            X: 300.0,
            Width: 100.0,
            IsActive: true,
            IncludePressure: false,
            LinkId: "UML1",
            Params: new Dictionary<string, string>
            {
                ["uml_pct"] = "30" // 30% recirculation
            });

        var umlTaps = new Dictionary<string, AirState>
        {
            ["UML1"] = ablTap
        };

        var request = new ChainCalculationRequest(
            CoreMedium.Zuluft,
            zulInlet,
            0.0,
            new[] { mixbox },
            umlTaps);

        var result = ChainCalculator.Calculate(request);

        Assert.Single(result.Steps);
        var step = result.Steps[0];

        // Outlet should be a mix of inlet and tap
        Assert.NotEqual(zulInlet, step.Outlet);
        Assert.NotEqual(ablTap, step.Outlet);

        // Mixed state should be between inlet and tap temperatures
        Assert.True(step.Outlet.T_C > zulInlet.T_C,
            "Mixed temperature should be warmer than cold inlet");
        Assert.True(step.Outlet.T_C < ablTap.T_C,
            "Mixed temperature should be cooler than warm tap");

        // UmluftTapState should be recorded
        Assert.NotNull(step.UmluftTapState);
        Assert.Equal(ablTap, step.UmluftTapState.Value);
    }

    [Fact]
    public void Mischbox_WithoutTap_PassesThroughUnchanged()
    {
        var inlet = Consistent(10.0, 6.0);

        var mixbox = new DeviceSpec(
            Id: 2,
            Name: "Mischbox",
            Typ: CoreApparatTyp.Mischbox,
            Medium: CoreMedium.Zuluft,
            X: 300.0,
            Width: 100.0,
            IsActive: true,
            IncludePressure: false,
            LinkId: "UML1",
            Params: new Dictionary<string, string>
            {
                ["uml_pct"] = "30"
            });

        var request = new ChainCalculationRequest(
            CoreMedium.Zuluft,
            inlet,
            0.0,
            new[] { mixbox });

        var result = ChainCalculator.Calculate(request);

        Assert.Single(result.Steps);
        var step = result.Steps[0];

        // Without tap, state should pass through unchanged
        Assert.Equal(inlet, step.Outlet);
        Assert.Null(step.UmluftTapState);
        Assert.Equal("No tap available", step.Note);
    }

    [Fact]
    public void CompleteUmluftScenario_TapInAblMixInZul()
    {
        // Simulate complete Umluft scenario:
        // 1. ABL chain with UmluftAbgriff (stores tap state)
        // 2. ZUL chain with Mischbox (uses tap state)

        var ablInlet = new AirState(23.0, 45.0, 8.0, 43.5, 1013.25);
        var zulInlet = new AirState(5.0, 90.0, 4.5, 16.5, 1013.25);

        // Step 1: ABL chain with tap
        var tap = new DeviceSpec(
            1, "UML-Tap", CoreApparatTyp.UmluftAbgriff, CoreMedium.Abluft,
            X: 200.0, Width: 100.0, IsActive: true, IncludePressure: false,
            LinkId: "UML1", Params: new Dictionary<string, string>());

        var ablRequest = new ChainCalculationRequest(
            CoreMedium.Abluft, ablInlet, 0.0, new[] { tap });

        var ablResult = ChainCalculator.Calculate(ablRequest);

        // TapStates must be available on the result for cross-chain propagation
        Assert.NotNull(ablResult.TapStates);
        Assert.True(ablResult.TapStates.ContainsKey("UML1"));
        var tappedState = ablResult.TapStates["UML1"];

        // Step 2: ZUL chain with mischbox
        var mixbox = new DeviceSpec(
            2, "Mischbox", CoreApparatTyp.Mischbox, CoreMedium.Zuluft,
            X: 150.0, Width: 100.0, IsActive: true, IncludePressure: false,
            LinkId: "UML1",
            Params: new Dictionary<string, string> { ["uml_pct"] = "40" });

        var umlTaps = new Dictionary<string, AirState> { ["UML1"] = tappedState };
        var zulRequest = new ChainCalculationRequest(
            CoreMedium.Zuluft, zulInlet, 0.0, new[] { mixbox }, umlTaps);

        var zulResult = ChainCalculator.Calculate(zulRequest);

        // Verify mixing occurred
        var mixStep = zulResult.Steps[0];
        Assert.True(mixStep.Outlet.T_C > zulInlet.T_C,
            "Mixing with warm tap should warm up cold inlet");
        Assert.True(mixStep.Outlet.T_C < tappedState.T_C,
            "Mixed state should be cooler than tap");

        // Verify tap state was recorded
        Assert.NotNull(mixStep.UmluftTapState);
        Assert.Equal(tappedState, mixStep.UmluftTapState.Value);
    }

    [Fact]
    public void MultipleUmluftPairs_NoCrossWiring()
    {
        // Two independent UmluftAbgriff devices with different LinkIds in Abluft
        var ablInlet = new AirState(24.0, 50.0, 9.0, 47.0, 1013.25);

        var tap1 = new DeviceSpec(
            1, "UML-Tap-A", CoreApparatTyp.UmluftAbgriff, CoreMedium.Abluft,
            X: 300.0, Width: 100.0, IsActive: true, IncludePressure: false,
            LinkId: "LINK_A", Params: new Dictionary<string, string>());

        var tap2 = new DeviceSpec(
            2, "UML-Tap-B", CoreApparatTyp.UmluftAbgriff, CoreMedium.Abluft,
            X: 100.0, Width: 100.0, IsActive: true, IncludePressure: false,
            LinkId: "LINK_B", Params: new Dictionary<string, string>());

        var ablRequest = new ChainCalculationRequest(
            CoreMedium.Abluft, ablInlet, 0.0, new[] { tap1, tap2 });

        var ablResult = ChainCalculator.Calculate(ablRequest);

        // Both taps must be present in TapStates
        Assert.NotNull(ablResult.TapStates);
        Assert.Equal(2, ablResult.TapStates.Count);
        Assert.True(ablResult.TapStates.ContainsKey("LINK_A"));
        Assert.True(ablResult.TapStates.ContainsKey("LINK_B"));

        // Two Mischbox devices in Zuluft, each linked to a different tap
        var zulInlet = new AirState(5.0, 90.0, 4.5, 16.5, 1013.25);

        var mix1 = new DeviceSpec(
            3, "Mix-A", CoreApparatTyp.Mischbox, CoreMedium.Zuluft,
            X: 100.0, Width: 100.0, IsActive: true, IncludePressure: false,
            LinkId: "LINK_A",
            Params: new Dictionary<string, string> { ["uml_pct"] = "50" });

        var mix2 = new DeviceSpec(
            4, "Mix-B", CoreApparatTyp.Mischbox, CoreMedium.Zuluft,
            X: 300.0, Width: 100.0, IsActive: true, IncludePressure: false,
            LinkId: "LINK_B",
            Params: new Dictionary<string, string> { ["uml_pct"] = "20" });

        var zulRequest = new ChainCalculationRequest(
            CoreMedium.Zuluft, zulInlet, 0.0, new[] { mix1, mix2 }, ablResult.TapStates);

        var zulResult = ChainCalculator.Calculate(zulRequest);

        Assert.Equal(2, zulResult.Steps.Count);

        // First mixer uses LINK_A tap
        var step1 = zulResult.Steps[0];
        Assert.NotNull(step1.UmluftTapState);
        Assert.Equal(ablResult.TapStates["LINK_A"], step1.UmluftTapState.Value);

        // Second mixer uses LINK_B tap
        var step2 = zulResult.Steps[1];
        Assert.NotNull(step2.UmluftTapState);
        Assert.Equal(ablResult.TapStates["LINK_B"], step2.UmluftTapState.Value);
    }

    [Fact]
    public void ChainWithoutTaps_TapStatesIsNull()
    {
        // A chain with no UmluftAbgriff should return null TapStates
        var inlet = MakeState();
        var device = MakeDevice(1, 100.0);

        var request = new ChainCalculationRequest(
            CoreMedium.Zuluft, inlet, 0.0, new[] { device });

        var result = ChainCalculator.Calculate(request);

        Assert.Null(result.TapStates);
    }

    // ── Gezeichnete Luftrichtung ──────────────────────────────────────────

    private static DeviceSpec MakePressureDevice(
        int id, double x, CoreMedium medium, string dpPa,
        CoreApparatTyp typ = CoreApparatTyp.Filter, bool isActive = true) =>
        new DeviceSpec(
            Id: id,
            Name: $"Device-{id}",
            Typ: typ,
            Medium: medium,
            X: x,
            Width: 100.0,
            IsActive: isActive,
            IncludePressure: true,
            LinkId: null,
            Params: new Dictionary<string, string> { ["dp_Pa"] = dpPa, ["eta"] = "60" });

    [Fact]
    public void Abluft_WithDrawnDirectionLeftToRight_IsOrderedAscending()
    {
        // Reine Abluftanlage: Abluft links, Luft strömt nach rechts
        var devices = new[]
        {
            MakePressureDevice(1, 300.0, CoreMedium.Abluft, "10"),
            MakePressureDevice(2, 100.0, CoreMedium.Abluft, "10"),
            MakePressureDevice(3, 200.0, CoreMedium.Abluft, "10"),
        };
        var request = new ChainCalculationRequest(
            CoreMedium.Abluft, MakeState(), 0.0, devices, FlowsLeftToRight: true);

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(new[] { 2, 3, 1 }, result.Steps.Select(s => s.DeviceId));
    }

    [Fact]
    public void Zuluft_WithDrawnDirectionRightToLeft_IsOrderedDescending()
    {
        var devices = new[]
        {
            MakePressureDevice(1, 100.0, CoreMedium.Zuluft, "10"),
            MakePressureDevice(2, 300.0, CoreMedium.Zuluft, "10"),
        };
        var request = new ChainCalculationRequest(
            CoreMedium.Zuluft, MakeState(), 0.0, devices, FlowsLeftToRight: false);

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(new[] { 2, 1 }, result.Steps.Select(s => s.DeviceId));
    }

    // ── Druckverlust saisonal inaktiver Apparate ────────────────────────────────

    [Fact]
    public void InactiveDevice_StillCountsItsPressureLoss()
    {
        var devices = new[]
        {
            MakePressureDevice(1, 100.0, CoreMedium.Zuluft, "100"),
            MakePressureDevice(2, 200.0, CoreMedium.Zuluft, "40", CoreApparatTyp.Lufterhitzer, isActive: false),
        };
        var request = new ChainCalculationRequest(CoreMedium.Zuluft, MakeState(), 0.0, devices);

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(140.0, result.SumLossPa, 6);
        Assert.Equal(40.0, result.Steps[1].DpLossPa, 6);
    }

    [Fact]
    public void InactiveHeater_DoesNotHeat()
    {
        var heater = new DeviceSpec(
            Id: 1, Name: "LE", Typ: CoreApparatTyp.Lufterhitzer, Medium: CoreMedium.Zuluft,
            X: 100.0, Width: 100.0, IsActive: false, IncludePressure: true, LinkId: null,
            Params: new Dictionary<string, string> { ["t_out"] = "30", ["dp_Pa"] = "40" });
        var start = MakeState(10.0);
        var request = new ChainCalculationRequest(CoreMedium.Zuluft, start, 0.0, new[] { heater });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(start, result.OutletState);
        Assert.Equal(40.0, result.SumLossPa, 6);
    }

    [Fact]
    public void InactiveFan_GivesNeitherPressureNorHeat()
    {
        var fan = MakePressureDevice(1, 100.0, CoreMedium.Zuluft, "800", CoreApparatTyp.Ventilator, isActive: false);
        var start = MakeState(10.0);
        var request = new ChainCalculationRequest(CoreMedium.Zuluft, start, 0.0, new[] { fan });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(start, result.OutletState);
        Assert.Equal(0.0, result.SumFanPa, 6);
        Assert.Equal(0.0, result.SumLossPa, 6);
    }

    [Fact]
    public void UmluftAbgriff_CountsItsPressureLoss()
    {
        var tap = new DeviceSpec(
            Id: 1, Name: "Abgriff", Typ: CoreApparatTyp.UmluftAbgriff, Medium: CoreMedium.Abluft,
            X: 100.0, Width: 100.0, IsActive: true, IncludePressure: true, LinkId: "U1",
            Params: new Dictionary<string, string> { ["dp_Pa"] = "10" });
        var request = new ChainCalculationRequest(CoreMedium.Abluft, MakeState(), 0.0, new[] { tap });

        var result = ChainCalculator.Calculate(request);

        Assert.Equal(10.0, result.SumLossPa, 6);
    }

    // ── Ventilatorwärme ───────────────────────────────────────────────

    [Fact]
    public void Fan_WarmsTheAirByPressureOverDensityHeatCapacityAndEfficiency()
    {
        var fan = MakePressureDevice(1, 100.0, CoreMedium.Zuluft, "800", CoreApparatTyp.Ventilator);
        var start = MakeState(10.0);
        var request = new ChainCalculationRequest(CoreMedium.Zuluft, start, 0.0, new[] { fan });

        var result = ChainCalculator.Calculate(request);

        // ΔT = 800 / (ρ_Anlage · 1006 · 0.60); ρ auf Meereshöhe bei 20 °C = 1.204 kg/m³
        var rho = new PlantAir(0.0).DensityKgM3;
        var expected = 800.0 / (rho * 1006.0 * 0.60);
        Assert.Equal(expected, result.OutletState.T_C - start.T_C, 3);
        Assert.InRange(result.OutletState.T_C - start.T_C, 1.05, 1.15);
        Assert.Equal(start.X_gPerKg, result.OutletState.X_gPerKg, 6);
    }

    [Fact]
    public void FanTemperatureRise_DoesNotDependOnTheInletTemperature()
    {
        // Der Volumenstrom gilt im Bezugszustand der Anlage – die Erwärmung hängt deshalb
        // nicht davon ab, wie kalt die Luft am Ventilator ist.
        var cold = ChainCalculator.Calculate(new ChainCalculationRequest(
            CoreMedium.Zuluft, MakeState(-10.0), 0.0,
            new[] { MakePressureDevice(1, 100.0, CoreMedium.Zuluft, "600", CoreApparatTyp.Ventilator) }));
        var warm = ChainCalculator.Calculate(new ChainCalculationRequest(
            CoreMedium.Zuluft, MakeState(30.0), 0.0,
            new[] { MakePressureDevice(1, 100.0, CoreMedium.Zuluft, "600", CoreApparatTyp.Ventilator) }));

        Assert.Equal(cold.OutletState.T_C - (-10.0), warm.OutletState.T_C - 30.0, 6);
    }

    [Theory]
    [InlineData(0.0, 60.0)]
    [InlineData(800.0, 0.0)]
    [InlineData(-50.0, 60.0)]
    public void FanTemperatureRise_IsZeroWithoutPressureOrEfficiency(double dpPa, double etaPercent)
    {
        Assert.Equal(0.0, DeviceEngine.FanTemperatureRise_K(dpPa, etaPercent, 0.0));
    }

    [Fact]
    public void FanTemperatureRise_IsLargerInThinAir()
    {
        // Gleicher Druck, weniger Luftmasse je m³ → mehr Erwärmung
        Assert.True(DeviceEngine.FanTemperatureRise_K(800.0, 60.0, 1500.0)
                  > DeviceEngine.FanTemperatureRise_K(800.0, 60.0, 0.0));
    }
}
