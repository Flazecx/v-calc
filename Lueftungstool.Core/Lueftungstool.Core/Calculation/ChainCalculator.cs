using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.Domain;

namespace Lueftungstool.Core.Calculation;

/// <summary>
/// Core-owned orchestrator that calculates a device chain in a UI-independent way.
/// Devices are sorted deterministically (medium-aware ordering), air state is propagated
/// step by step, and per-device results together with summed pressure values are returned.
/// Supports Umluft (recirculation) via tap/mix devices.
/// </summary>
public static class ChainCalculator
{
    /// <summary>
    /// Calculates a device chain from a <see cref="ChainCalculationRequest"/> and returns
    /// a <see cref="ChainCalculationResult"/> with per-device step results and
    /// aggregated pressure totals.
    /// </summary>
    /// <param name="request">The chain calculation request. Must not be null.</param>
    /// <returns>A <see cref="ChainCalculationResult"/> representing the final chain state.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="request"/> is null.</exception>
    public static ChainCalculationResult Calculate(ChainCalculationRequest request)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        if (request.Devices is null)
            return new ChainCalculationResult(request.StartState, 0.0, 0.0, Array.Empty<DeviceStepResult>(), null);

        // Alle Apparate in Luftrichtung, auch die saisonal inaktiven: Sie verändern den
        // Luftzustand nicht, stehen aber weiter im Luftstrom und kosten Druck.
        // Die Luftrichtung kommt aus der Zeichnung; ohne Angabe gilt die Anordnung der
        // Zu-/Abluftanlage (Ab- und Fortluft strömen von rechts nach links).
        var leftToRight = request.FlowsLeftToRight ?? !IsExhaustMedium(request.Medium);
        var orderedDevices = leftToRight
            ? request.Devices.OrderBy(d => d.X).ThenBy(d => d.Id).ToList()
            : request.Devices.OrderByDescending(d => d.X).ThenByDescending(d => d.Id).ToList();

        var currentState = Psychrometrics.Psychrometrics.ClampState(request.StartState, request.Height_m);
        var steps = new List<DeviceStepResult>(orderedDevices.Count);
        var umluftTapsOut = new Dictionary<string, AirState>();
        double sumLossPa = 0.0;
        double sumFanPa = 0.0;

        foreach (var device in orderedDevices)
        {
            var inlet = currentState;

            // Saisonal ausser Betrieb: Der Luftzustand bleibt, der Druckverlust zählt.
            // Ein abgestellter Ventilator fördert und erwärmt nicht; ein abgestellter Umluft-
            // Abgriff gibt keine Luft ab, bleibt aber als Formstück im Luftstrom.
            if (!device.IsActive)
            {
                var dpInactivePa = device.Typ == ApparatTyp.Ventilator
                    ? 0.0
                    : PressureLossPa(device);

                steps.Add(new DeviceStepResult(
                    device.Id,
                    inlet,
                    inlet,
                    dpInactivePa,
                    0.0,
                    "Saisonal ausser Betrieb",
                    null,
                    IsActive: false));

                sumLossPa += dpInactivePa;
                continue;
            }

            // Handle UmluftAbgriff (tap): store state and pass through unchanged
            if (device.Typ == ApparatTyp.UmluftAbgriff)
            {
                if (!string.IsNullOrWhiteSpace(device.LinkId))
                {
                    umluftTapsOut[device.LinkId] = inlet;
                }

                // Der Abgriff verändert den Luftzustand nicht, kostet aber Druck
                var dpTapPa = PressureLossPa(device);

                steps.Add(new DeviceStepResult(
                    device.Id,
                    inlet,
                    inlet,
                    dpTapPa,
                    0.0,
                    "Umluft tap (state stored)",
                    null));

                sumLossPa += dpTapPa;
                // State unchanged
                continue;
            }

            // Handle Mischbox (mix): mix with tapped state if available
            if (device.Typ == ApparatTyp.Mischbox)
            {
                var outlet = inlet; // Default: no mixing
                AirState? tapState = null;

                if (!string.IsNullOrWhiteSpace(device.LinkId))
                {
                    // Try to get tap from either incoming taps or locally stored taps
                    AirState? tapFromDict = null;
                    if ((request.UmluftTaps != null && request.UmluftTaps.TryGetValue(device.LinkId, out var incomingTap))
                        || umluftTapsOut.TryGetValue(device.LinkId, out incomingTap))
                    {
                        tapFromDict = incomingTap;
                    }

                    if (tapFromDict.HasValue)
                    {
                        tapState = tapFromDict.Value;

                        // Read mixing percentage
                        var umlPctStr = device.Params.TryGetValue("uml_pct", out var pctStr) ? pctStr : null;
                        var umlPct = Parse.PercentOrDefault(umlPctStr, 0.0);
                        var mixFraction = Math.Clamp(umlPct / 100.0, 0.0, 1.0);

                        // Mix: tapState gets mixFraction, inlet gets (1-mixFraction)
                        outlet = WrgEngine.MixByMass(tapState.Value, inlet, mixFraction, request.Height_m);
                        outlet = Psychrometrics.Psychrometrics.ClampState(outlet, request.Height_m);
                    }
                }

                // Calculate pressure for Mischbox (even if not mixing)
                double dpMischboxLossPa = 0.0;
                if (device.IncludePressure)
                {
                    var dpParam = device.Params.TryGetValue("dp_Pa", out var dpStr) ? dpStr : null;
                    dpMischboxLossPa = Parse.NonNegativeOrDefault(dpParam, 0.0);
                }

                steps.Add(new DeviceStepResult(
                    device.Id,
                    inlet,
                    outlet,
                    dpMischboxLossPa,
                    0.0,
                    tapState != null ? $"Mixed {device.Params.GetValueOrDefault("uml_pct", "0")}% recirculation" : "No tap available",
                    tapState));

                sumLossPa += dpMischboxLossPa;
                currentState = outlet;
                continue;
            }

            // Normal devices: apply physics
            var outletState = DeviceEngine.ApplyDevice(
                device.Typ,
                device.Params,
                inlet,
                request.Height_m);

            // Clamp state after each device to prevent supersaturation
            outletState = Psychrometrics.Psychrometrics.ClampState(outletState, request.Height_m);

            // Calculate pressure contributions
            double dpLossPa = 0.0;
            double dpFanPa = 0.0;

            // Extract pressure drop if device includes pressure
            if (device.IncludePressure)
            {
                var dpParam = device.Params.TryGetValue("dp_Pa", out var dpStr) ? dpStr : null;
                var dp = Parse.NonNegativeOrDefault(dpParam, 0.0);

                if (device.Typ == ApparatTyp.Ventilator)
                {
                    // Fans contribute positive pressure
                    dpFanPa = dp;
                }
                else
                {
                    // Other devices contribute pressure loss
                    dpLossPa = dp;
                }
            }

            steps.Add(new DeviceStepResult(
                device.Id,
                inlet,
                outletState,
                dpLossPa,
                dpFanPa,
                null,
                null));

            sumLossPa += dpLossPa;
            sumFanPa += dpFanPa;
            currentState = outletState;
        }

        return new ChainCalculationResult(
            currentState,
            sumLossPa,
            sumFanPa,
            steps,
            umluftTapsOut.Count > 0 ? umluftTapsOut : null);
    }

    /// <summary>
    /// Luftseitiger Druckverlust eines Apparats aus seinem Feld «dp_Pa»; 0, wenn der
    /// Apparat nicht in die Druckbilanz zählt.
    /// </summary>
    private static double PressureLossPa(DeviceSpec device)
    {
        if (!device.IncludePressure) return 0.0;

        var dpParam = device.Params.TryGetValue("dp_Pa", out var dpStr) ? dpStr : null;
        return Parse.NonNegativeOrDefault(dpParam, 0.0);
    }

    /// <summary>
    /// Determines if a medium represents an exhaust stream that flows right-to-left.
    /// </summary>
    private static bool IsExhaustMedium(Medium medium)
    {
        return medium == Medium.Abluft || medium == Medium.Fortluft;
    }
}
