using Lueftungstool.Wpf.Services.Schema;

namespace Lueftungstool.Tests;

public class DxfImportServiceTests
{
    // ── FloorPlanLine record ─────────────────────────────────────────────────

    [Fact]
    public void FloorPlanLine_RecordEquality()
    {
        var a = new FloorPlanLine(0, 0, 100, 100, "0");
        var b = new FloorPlanLine(0, 0, 100, 100, "0");
        Assert.Equal(a, b);
    }

    // ── ImportedFloorPlan record ─────────────────────────────────────────────

    [Fact]
    public void ImportedFloorPlan_EmptyPlan()
    {
        var plan = new ImportedFloorPlan(
            Array.Empty<FloorPlanLine>(),
            Array.Empty<FloorPlanText>(),
            0, 0);

        Assert.Empty(plan.Lines);
        Assert.Empty(plan.Texts);
    }
}
