using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.Factories;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the <see cref="ReportContextFactory.BuildTenderSnapshotFromPositions"/> logic.
/// Verifies that the tender snapshot used for PDF/report output:
/// - Excludes positions where <c>IsIncluded == false</c>
/// - Never includes <c>InternalRemarks</c>
/// - Includes <c>PrintRemarks</c>
/// - Groups positions by BKP code
/// - Sorts positions by SortOrder within each group
/// - Produces a neutral (empty) snapshot when the tender list is empty
/// </summary>
public class TenderSnapshotTests
{
    // ── exclusion of IsIncluded=false ────────────────────────────────────────

    [Fact]
    public void Snapshot_ExcludesPositionWhereIsIncludedIsFalse()
    {
        var positions = new List<AssignedTenderPosition>
        {
            MakePosition("451", "Included", isIncluded: true),
            MakePosition("451", "Excluded", isIncluded: false)
        };

        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(positions, "Anlage A");

        var allTitles = snapshot.Chapters.SelectMany(c => c.Positions).Select(p => p.Title).ToList();
        Assert.Contains("Included", allTitles);
        Assert.DoesNotContain("Excluded", allTitles);
    }

    [Fact]
    public void Snapshot_AllExcluded_ProducesEmptyChapters()
    {
        var positions = new List<AssignedTenderPosition>
        {
            MakePosition("451", "A", isIncluded: false),
            MakePosition("452", "B", isIncluded: false)
        };

        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(positions, "Test");

        Assert.Empty(snapshot.Chapters);
    }

    // ── InternalRemarks must never appear ─────────────────────────────────────

    [Fact]
    public void Snapshot_DoesNotContainInternalRemarks()
    {
        var position = MakePosition("451", "Title", isIncluded: true);
        position.InternalRemarks = "Secret internal note — must not be printed.";
        position.PrintRemarks    = "This is allowed.";

        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(
            new[] { position }, "Anlage");

        var snap = snapshot.Chapters.Single().Positions.Single();

        // TenderPositionSnapshot has no InternalRemarks field by design
        // Verify the printed remark is present and the snapshot has no InternalRemarks field
        Assert.Equal("This is allowed.", snap.PrintRemarks);
        // The record type does not expose InternalRemarks; this verifies the design contract.
        var props = typeof(TenderPositionSnapshot).GetProperties();
        Assert.DoesNotContain(props, p => p.Name == "InternalRemarks");
    }

    // ── PrintRemarks are included ─────────────────────────────────────────────

    [Fact]
    public void Snapshot_IncludesPrintRemarks()
    {
        var position = MakePosition("451", "Filter", isIncluded: true);
        position.PrintRemarks = "G4 class filter.";

        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(
            new[] { position }, "Anlage");

        var snap = snapshot.Chapters.Single().Positions.Single();
        Assert.Equal("G4 class filter.", snap.PrintRemarks);
    }

    [Fact]
    public void Snapshot_NullPrintRemarks_StaysNull()
    {
        var position = MakePosition("451", "Fan", isIncluded: true);
        position.PrintRemarks = null;

        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(
            new[] { position }, "Anlage");

        var snap = snapshot.Chapters.Single().Positions.Single();
        Assert.Null(snap.PrintRemarks);
    }

    // ── grouping by BKP ──────────────────────────────────────────────────────

    [Fact]
    public void Snapshot_GroupsByBkpCode()
    {
        var positions = new List<AssignedTenderPosition>
        {
            MakePosition("452", "Fan",    isIncluded: true),
            MakePosition("451", "Filter", isIncluded: true),
            MakePosition("451", "Duct",   isIncluded: true)
        };

        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(positions, "Anlage");

        Assert.Equal(2, snapshot.Chapters.Count);

        var bkp451 = snapshot.Chapters.First(c => c.BkpCode == "451");
        var bkp452 = snapshot.Chapters.First(c => c.BkpCode == "452");

        Assert.Equal(2, bkp451.Positions.Count);
        Assert.Single(bkp452.Positions);
    }

    [Fact]
    public void Snapshot_ChaptersOrderedByBkpCode()
    {
        var positions = new List<AssignedTenderPosition>
        {
            MakePosition("BKP-C", "C", isIncluded: true),
            MakePosition("BKP-A", "A", isIncluded: true),
            MakePosition("BKP-B", "B", isIncluded: true)
        };

        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(positions, "Anlage");

        var codes = snapshot.Chapters.Select(c => c.BkpCode).ToList();
        Assert.Equal(new[] { "BKP-A", "BKP-B", "BKP-C" }, codes);
    }

    // ── sorting by SortOrder ─────────────────────────────────────────────────

    [Fact]
    public void Snapshot_PositionsWithinChapterSortedBySortOrder()
    {
        var p1 = MakePosition("451", "Third",  isIncluded: true); p1.SortOrder = 30;
        var p2 = MakePosition("451", "First",  isIncluded: true); p2.SortOrder = 10;
        var p3 = MakePosition("451", "Second", isIncluded: true); p3.SortOrder = 20;

        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(
            new[] { p1, p2, p3 }, "Anlage");

        var titles = snapshot.Chapters.Single().Positions.Select(p => p.Title).ToList();
        Assert.Equal(new[] { "First", "Second", "Third" }, titles);
    }

    // ── empty tender list ─────────────────────────────────────────────────────

    [Fact]
    public void Snapshot_EmptyPositionList_ReturnsSnapshotWithEmptyChapters()
    {
        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(
            System.Array.Empty<AssignedTenderPosition>(), "Empty Anlage");

        Assert.Equal("Empty Anlage", snapshot.AnlageName);
        Assert.Empty(snapshot.Chapters);
    }

    // ── IsOptional flag is propagated ────────────────────────────────────────

    [Fact]
    public void Snapshot_IsOptionalFlag_PropagatedFromPosition()
    {
        var pos = MakePosition("451", "Optional item", isIncluded: true);
        pos.IsOptional = true;

        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(
            new[] { pos }, "Anlage");

        var snap = snapshot.Chapters.Single().Positions.Single();
        Assert.True(snap.IsOptional);
    }

    // ── AnlageName is propagated ─────────────────────────────────────────────

    [Fact]
    public void Snapshot_AnlageName_IsSetCorrectly()
    {
        var snapshot = ReportContextFactory.BuildTenderSnapshotFromPositions(
            new[] { MakePosition("451", "P", isIncluded: true) }, "Spezielle Anlage");

        Assert.Equal("Spezielle Anlage", snapshot.AnlageName);
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private static AssignedTenderPosition MakePosition(
        string bkpCode, string title, bool isIncluded)
        => new()
        {
            BkpCode    = bkpCode,
            Title      = title,
            TenderText = "Some tender text.",
            Unit       = "St",
            Quantity   = 1.0,
            IsIncluded = isIncluded,
            SortOrder  = 10
        };
}
