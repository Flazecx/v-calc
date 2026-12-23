using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Verbindungs-/Signallinien der MSRL-Komponenten gehen vom Symbol-„Kopf" aus
/// (Fühler-Kreis oben, Motor-Viereck/Kreis, Wächter-Kasten) — NICHT vom unteren
/// Stiel/Strich. Geprüft über <see cref="IoPointViewModel.ConnectionAnchor"/>.
/// </summary>
public class IoConnectionAnchorTests
{
    private static IoPointViewModel Io(IoPointType type, string signal = "") => new()
    {
        Type = type,
        SignalType = signal,
        CanvasLeft = 100,
        CanvasTop = 50,
    };

    [Theory]
    [InlineData(IoPointType.TemperatureSensor)]          // Lollipop: Kreis oben, Stiel unten
    [InlineData(IoPointType.DifferentialPressureSwitch)] // kreisloser Kasten → MarkerAnchor
    public void Sensor_Anchor_IsAtHead_AboveCenter(IoPointType type)
    {
        var io = Io(type);
        var (ax, ay) = io.ConnectionAnchor();

        double center = io.CanvasTop + io.RenderHeight / 2.0;
        Assert.True(ay < center, $"Anker {ay} sollte über der Mitte {center} liegen (Kopf oben).");
        Assert.True(ay > io.CanvasTop, "Anker darf nicht oberhalb des Symbols liegen.");
        Assert.InRange(ax, io.CanvasLeft, io.CanvasLeft + io.RenderWidth);
    }

    [Fact]
    public void Motor_Anchor_IsAtBoxCircle_AboveCenter()
    {
        var io = Io(IoPointType.DamperActuator, signal: "AO"); // MotorStetig (Kreis im Viereck)
        var (_, ay) = io.ConnectionAnchor();

        Assert.True(ay < io.CanvasTop + io.RenderHeight / 2.0,
            "Motor-Anschluss soll am Kreis/Viereck (oben) liegen, nicht am unteren Stiel.");
    }

    [Fact]
    public void LeadOut_DocksAtHeadEdge_AndJogsTowardTarget()
    {
        var io = Io(IoPointType.TemperatureSensor); // Fühler mit Bubble-Kreis
        var (cx, cy) = io.ConnectionAnchor();
        double r = io.HeadRadiusX();
        Assert.True(r > 1.0, "Fühler-Bubble hat einen Radius > 0");

        // Ziel rechts → Andocken an der RECHTEN Aussenkante, kurzer Versatz nach rechts.
        var (edgeR, leadR) = io.ConnectionLeadOut(cx + 500);
        Assert.Equal(cx + r, edgeR.X, 1);
        Assert.Equal(cy, edgeR.Y, 1);            // auf Kopfhöhe, NICHT unterer Stiel
        Assert.True(leadR.X > edgeR.X);          // Stub führt nach aussen
        Assert.True(System.Math.Abs(edgeR.X - cx) > 1.0, "dockt an der Kante an, nicht im Zentrum");

        // Ziel links → linke Kante.
        var (edgeL, leadL) = io.ConnectionLeadOut(cx - 500);
        Assert.Equal(cx - r, edgeL.X, 1);
        Assert.True(leadL.X < edgeL.X);
    }

    [Fact]
    public void DigitalFunction_WithoutGlyph_FallsBackToFootprintCenter()
    {
        var io = Io(IoPointType.EndSwitch); // kein eigenes Symbol → Box + Kürzel
        var (ax, ay) = io.ConnectionAnchor();

        Assert.Equal(io.CanvasLeft + io.RenderWidth / 2.0, ax, 3);
        Assert.Equal(io.CanvasTop + io.RenderHeight / 2.0, ay, 3);
    }
}
