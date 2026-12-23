using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests verifying that room airflow aggregation is consistent across all modules:
/// VdotRequired_m3h is the authoritative aggregate value (= Qv_m3h, rounded up to 10 m³/h).
/// All totals — room book (RoomsViewModel), Anlage (AnlageViewModel), and dashboard —
/// must aggregate the same value.
/// </summary>
public class RoomAirflowAggregationTests
{
    // ── VdotRequired_m3h == Qv_m3h (authoritative = rounded) ───────────────

    [Fact]
    public void VdotRequired_m3h_EqualsQv_m3h_ForTypicalRoom()
    {
        var room = new RoomRowViewModel
        {
            Area_m2 = 30,
            Persons = 3,
            VdotPerArea_m3h = 2,     // 30 × 2 = 60 m³/h
            VdotPerPerson_m3h = 30,  // 3 × 30 = 90 m³/h → QvProv = 90, Qv = 90 (multiple of 10)
        };

        Assert.Equal(room.Qv_m3h, room.VdotRequired_m3h);
    }

    [Fact]
    public void VdotRequired_m3h_EqualsQv_m3h_WhenRoundingApplies()
    {
        // QvProv will be 95 m³/h (not a multiple of 10) → Qv_m3h rounds up to 100
        var room = new RoomRowViewModel
        {
            Area_m2 = 10,
            Persons = 0,
            VdotPerArea_m3h = 9.5, // 10 × 9.5 = 95 m³/h → rounds up to 100
            VdotPerPerson_m3h = 0,
        };

        Assert.Equal(95.0, room.QvProv_m3h);
        Assert.Equal(100.0, room.Qv_m3h);
        Assert.Equal(100.0, room.VdotRequired_m3h); // must equal Qv_m3h, NOT QvProv_m3h
    }

    [Fact]
    public void VdotRequired_m3h_DoesNotEqualQvProv_WhenRoundingApplies()
    {
        // With rounding, VdotRequired_m3h should be the rounded value, not the provisional one
        var room = new RoomRowViewModel
        {
            Area_m2 = 10,
            Persons = 0,
            VdotPerArea_m3h = 9.5, // 95 m³/h → rounded to 100
            VdotPerPerson_m3h = 0,
        };

        Assert.NotEqual(room.QvProv_m3h, room.VdotRequired_m3h);
        Assert.Equal(room.Qv_m3h, room.VdotRequired_m3h);
    }

    // ── Rounding-sensitive cases ─────────────────────────────────────────────

    [Theory]
    [InlineData(10.0, 10.0)]   // exact multiple → no change
    [InlineData(11.0, 20.0)]   // just above 10 → round up to 20
    [InlineData(19.9, 20.0)]   // just below 20 → round up to 20
    [InlineData(20.0, 20.0)]   // exact multiple → no change
    [InlineData(21.0, 30.0)]   // just above 20 → round up to 30
    [InlineData(95.0, 100.0)]  // common real-world case
    [InlineData(100.0, 100.0)] // exact → no change
    [InlineData(101.0, 110.0)] // just above 100
    public void Qv_m3h_RoundsUpToNearest10(double qvProv, double expectedQv)
    {
        // Force QvProv_m3h to desired value by setting area and zeroing other contributions
        var room = new RoomRowViewModel
        {
            Area_m2 = qvProv, // VdotPerArea_m3h defaults to 2, but we need exact control
            Persons = 0,
            VdotPerArea_m3h = 1.0, // Area_m2 × 1.0 = qvProv exactly
        };

        Assert.Equal(qvProv, room.QvProv_m3h, precision: 5);
        Assert.Equal(expectedQv, room.Qv_m3h, precision: 5);
        Assert.Equal(expectedQv, room.VdotRequired_m3h, precision: 5);
    }

    // ── Cross-module aggregation consistency ─────────────────────────────────

    [Fact]
    public void RoomsViewModel_TotalVdot_MatchesDashboardTotal()
    {
        // Arrange: two rooms that trigger rounding
        var room1 = new RoomRowViewModel { Area_m2 = 10, Persons = 0, VdotPerArea_m3h = 9.5 }; // 95 → 100
        var room2 = new RoomRowViewModel { Area_m2 = 10, Persons = 0, VdotPerArea_m3h = 3.1 }; // 31 → 40

        var roomsVm = new RoomsViewModel();
        roomsVm.Rooms.Clear();
        roomsVm.Rooms.Add(room1);
        roomsVm.Rooms.Add(room2);

        var dashboard = new DashboardViewModel();
        dashboard.Update(
            roomsVm.Rooms,
            projectPath: null,
            sachbearbeiter: null,
            standort: null,
            klimaStation: null,
            anlagen: System.Array.Empty<AnlageContentVm>());

        // Both totals must be identical (both aggregate VdotRequired_m3h = Qv_m3h)
        Assert.Equal(roomsVm.TotalVdot_m3h, dashboard.TotalVdot_m3h);
    }

    [Fact]
    public void AnlageViewModel_TotalVdot_MatchesRoomsViewModelTotal_WhenAllRoomsAssigned()
    {
        // Arrange: two rooms with rounding
        var room1 = new RoomRowViewModel { Area_m2 = 10, Persons = 0, VdotPerArea_m3h = 9.5 }; // 95 → 100
        var room2 = new RoomRowViewModel { Area_m2 = 10, Persons = 0, VdotPerArea_m3h = 3.1 }; // 31 → 40

        var anlage = new AnlageViewModel();
        anlage.RoomAssignments.Add(new RoomAssignmentViewModel(room1, isAssigned: true));
        anlage.RoomAssignments.Add(new RoomAssignmentViewModel(room2, isAssigned: true));

        var roomsVm = new RoomsViewModel();
        roomsVm.Rooms.Clear();
        roomsVm.Rooms.Add(room1);
        roomsVm.Rooms.Add(room2);

        // Both sums must equal: 100 + 40 = 140
        Assert.Equal(140.0, roomsVm.TotalVdot_m3h);
        Assert.Equal(140.0, anlage.TotalVdot_m3h);
    }

    [Fact]
    public void AllModules_AggregateRoundedValue_NotProvisionalValue()
    {
        // Arrange: one room where rounding makes a difference (95 → 100)
        var room = new RoomRowViewModel { Area_m2 = 10, Persons = 0, VdotPerArea_m3h = 9.5 };

        Assert.Equal(95.0, room.QvProv_m3h);  // provisional is 95
        Assert.Equal(100.0, room.Qv_m3h);      // rounded is 100

        // RoomsViewModel total
        var roomsVm = new RoomsViewModel();
        roomsVm.Rooms.Clear();
        roomsVm.Rooms.Add(room);
        Assert.Equal(100.0, roomsVm.TotalVdot_m3h);  // must use rounded

        // AnlageViewModel total
        var anlage = new AnlageViewModel();
        anlage.RoomAssignments.Add(new RoomAssignmentViewModel(room, isAssigned: true));
        Assert.Equal(100.0, anlage.TotalVdot_m3h);  // must use rounded

        // Dashboard total
        var dashboard = new DashboardViewModel();
        dashboard.Update(roomsVm.Rooms, null, null, null, null, System.Array.Empty<AnlageContentVm>());
        Assert.Equal(100.0, dashboard.TotalVdot_m3h);  // must use rounded
    }

    [Fact]
    public void RoomAssignmentViewModel_VdotRequired_EqualsRoomQv_m3h()
    {
        // The VdotRequired_m3h exposed on RoomAssignmentViewModel must also reflect
        // the authoritative rounded value
        var room = new RoomRowViewModel { Area_m2 = 10, Persons = 0, VdotPerArea_m3h = 9.5 }; // 95 → 100
        var assignment = new RoomAssignmentViewModel(room, isAssigned: true);

        // Verify the assignment wraps the correct room and is assigned
        Assert.Same(room, assignment.Room);
        Assert.True(assignment.IsAssigned);

        Assert.Equal(100.0, assignment.VdotRequired_m3h);
        Assert.Equal(room.Qv_m3h, assignment.VdotRequired_m3h);
    }

    // ── Save/reload stability (value must not change on round-trip) ──────────

    [Fact]
    public void VdotRequired_m3h_IsStableOnRepeatedAccess()
    {
        // VdotRequired_m3h = Qv_m3h = RoundUpTo10(QvProv_m3h)
        // Since VdotRequired_m3h is now the already-rounded value (not a further input),
        // reading it twice must yield the same result.
        var room = new RoomRowViewModel { Area_m2 = 10, Persons = 0, VdotPerArea_m3h = 9.5 };

        var first = room.VdotRequired_m3h;
        var second = room.VdotRequired_m3h;

        Assert.Equal(first, second);
        Assert.Equal(100.0, first);
    }
}
