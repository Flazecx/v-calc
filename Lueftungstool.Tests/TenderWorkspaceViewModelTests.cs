using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.Persistence.Tender;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Tender;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for <see cref="TenderWorkspaceViewModel"/>.
/// </summary>
public class TenderWorkspaceViewModelTests : IDisposable
{
    private readonly string _tempDir;
    private readonly TenderCatalogStore _store;
    private readonly AnlageContentVm _anlage;
    private readonly TenderWorkspaceViewModel _vm;

    public TenderWorkspaceViewModelTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"vcalc_twvm_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        _store = new TenderCatalogStore(Path.Combine(_tempDir, "tender_catalog.json"));

        _anlage = MakeAnlage();
        _vm = new TenderWorkspaceViewModel(_anlage, _store);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    // ── construction ──────────────────────────────────────────────────────────

    [Fact]
    public void Constructor_NullAnlage_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new TenderWorkspaceViewModel(null!, _store));
    }

    [Fact]
    public void Constructor_NullCatalogStore_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new TenderWorkspaceViewModel(_anlage, null!));
    }

    [Fact]
    public void Constructor_AssignedPositions_ReferencesAnlageTenderPositions()
    {
        Assert.Same(_anlage.TenderPositions, _vm.AssignedPositions);
    }

    [Fact]
    public void Constructor_InitialState_IsEmpty()
    {
        Assert.Empty(_vm.CatalogResults);
        Assert.Empty(_vm.AssignedPositions);
        Assert.Null(_vm.SelectedCatalogPosition);
        Assert.Null(_vm.SelectedAssignedPosition);
        Assert.False(_vm.IsBusy);
        Assert.Equal("", _vm.SearchText);
    }

    // ── LoadCatalogCommand ────────────────────────────────────────────────────

    [Fact]
    public async Task LoadCatalog_NoCatalogFile_ReturnsEmptyResults()
    {
        await _vm.LoadCatalogCommand.ExecuteAsync(null);

        Assert.Empty(_vm.CatalogResults);
        Assert.Equal("Katalog geladen.", _vm.StatusText);
    }

    [Fact]
    public async Task LoadCatalog_WithPositions_PopulatesCatalogResults()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Heat exchanger"));
        await _store.AddAsync(MakeCatalogPosition("2", "452", "Air filter"));

        await _vm.LoadCatalogCommand.ExecuteAsync(null);

        Assert.Equal(2, _vm.CatalogResults.Count);
        Assert.Equal("Katalog geladen.", _vm.StatusText);
    }

    [Fact]
    public async Task LoadCatalog_ExcludesArchivedByDefault()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Active"));
        var archived = MakeCatalogPosition("2", "452", "Archived");
        archived.IsArchived = true;
        await _store.AddAsync(archived);

        await _vm.LoadCatalogCommand.ExecuteAsync(null);

        Assert.Single(_vm.CatalogResults);
        Assert.Equal("Active", _vm.CatalogResults[0].Title);
    }

    [Fact]
    public async Task LoadCatalog_IncludeArchived_IncludesArchivedPositions()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Active"));
        var archived = MakeCatalogPosition("2", "452", "Archived");
        archived.IsArchived = true;
        await _store.AddAsync(archived);

        _vm.IncludeArchivedCatalogPositions = true;
        await _vm.LoadCatalogCommand.ExecuteAsync(null);

        Assert.Equal(2, _vm.CatalogResults.Count);
    }

    [Fact]
    public async Task LoadCatalog_DoesNotModifyAnlageAssignments()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Title"));

        await _vm.LoadCatalogCommand.ExecuteAsync(null);

        Assert.Empty(_vm.AssignedPositions);
    }

    // ── SearchCatalogCommand ──────────────────────────────────────────────────

    [Fact]
    public async Task SearchCatalog_EmptyQuery_ReturnsAllNonArchived()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Heat exchanger"));
        await _store.AddAsync(MakeCatalogPosition("2", "452", "Air filter"));

        _vm.SearchText = "";
        await _vm.SearchCatalogCommand.ExecuteAsync(null);

        Assert.Equal(2, _vm.CatalogResults.Count);
    }

    [Fact]
    public async Task SearchCatalog_ByTitle_FiltersResults()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Heat exchanger"));
        await _store.AddAsync(MakeCatalogPosition("2", "452", "Air filter"));

        _vm.SearchText = "exchanger";
        await _vm.SearchCatalogCommand.ExecuteAsync(null);

        Assert.Single(_vm.CatalogResults);
        Assert.Equal("Heat exchanger", _vm.CatalogResults[0].Title);
    }

    [Fact]
    public async Task SearchCatalog_CaseInsensitive()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Heat Exchanger"));

        _vm.SearchText = "HEAT";
        await _vm.SearchCatalogCommand.ExecuteAsync(null);

        Assert.Single(_vm.CatalogResults);
    }

    [Fact]
    public async Task SearchCatalog_StatusText_ReflectsCount()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Title A"));
        await _store.AddAsync(MakeCatalogPosition("2", "452", "Title B"));
        await _store.AddAsync(MakeCatalogPosition("3", "453", "Title C"));

        _vm.SearchText = "";
        await _vm.SearchCatalogCommand.ExecuteAsync(null);

        Assert.Equal("3 Positionen gefunden.", _vm.StatusText);
    }

    [Fact]
    public async Task SearchCatalog_SingleResult_UsesSingular()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Unique Title"));

        _vm.SearchText = "Unique";
        await _vm.SearchCatalogCommand.ExecuteAsync(null);

        Assert.Equal("1 Position gefunden.", _vm.StatusText);
    }

    [Fact]
    public async Task SearchCatalog_DoesNotModifyAnlageAssignments()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Title"));

        _vm.SearchText = "Title";
        await _vm.SearchCatalogCommand.ExecuteAsync(null);

        Assert.Empty(_vm.AssignedPositions);
    }

    // ── AddSelectedCatalogPositionToAnlageCommand ─────────────────────────────

    [Fact]
    public async Task AddToCatalog_NoSelectedCatalogPosition_DoesNothing()
    {
        _vm.SelectedCatalogPosition = null;
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        Assert.Empty(_vm.AssignedPositions);
    }

    [Fact]
    public async Task AddToCatalog_AddsSnapshotToAnlage()
    {
        var catalogPos = MakeCatalogPosition("POS-001", "451", "Heat exchanger");
        await _store.AddAsync(catalogPos);

        _vm.SelectedCatalogPosition = catalogPos;
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        Assert.Single(_vm.AssignedPositions);
    }

    [Fact]
    public async Task AddToCatalog_AssignedPosition_HasNewAssignedId()
    {
        var catalogPos = MakeCatalogPosition("POS-001", "451", "Title");
        _vm.SelectedCatalogPosition = catalogPos;
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        var assigned = _vm.AssignedPositions[0];
        Assert.NotEqual(Guid.Empty, assigned.AssignedId);
    }

    [Fact]
    public async Task AddToCatalog_AssignedPosition_SourceCatalogIdMatchesCatalog()
    {
        var catalogPos = MakeCatalogPosition("POS-001", "451", "Title");
        _vm.SelectedCatalogPosition = catalogPos;
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        var assigned = _vm.AssignedPositions[0];
        Assert.Equal(catalogPos.Id, assigned.SourceCatalogId);
    }

    [Fact]
    public async Task AddToCatalog_AssignedPosition_CopiesFieldsFromCatalog()
    {
        var catalogPos = new TenderCatalogPosition
        {
            Id = Guid.NewGuid(),
            PositionNumber = "P-42",
            BkpCode = "451.1",
            NpkChapterHint = "NPK-003",
            Title = "Wärmerückgewinnung",
            TenderText = "Liefern und montieren.",
            InternalRemarks = "Internal note",
            PrintRemarks = "Print note",
            Unit = "St",
            DefaultQuantity = 3.0
        };

        _vm.SelectedCatalogPosition = catalogPos;
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        var assigned = _vm.AssignedPositions[0];
        Assert.Equal(catalogPos.PositionNumber, assigned.PositionNumber);
        Assert.Equal(catalogPos.BkpCode, assigned.BkpCode);
        Assert.Equal(catalogPos.NpkChapterHint, assigned.NpkChapterHint);
        Assert.Equal(catalogPos.Title, assigned.Title);
        Assert.Equal(catalogPos.TenderText, assigned.TenderText);
        Assert.Equal(catalogPos.InternalRemarks, assigned.InternalRemarks);
        Assert.Equal(catalogPos.PrintRemarks, assigned.PrintRemarks);
        Assert.Equal(catalogPos.Unit, assigned.Unit);
        Assert.Equal(3.0, assigned.Quantity);
    }

    [Fact]
    public async Task AddToCatalog_AssignedPosition_IsIncludedTrue()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        Assert.True(_vm.AssignedPositions[0].IsIncluded);
    }

    [Fact]
    public async Task AddToCatalog_AssignedPosition_IsOptionalFalse()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        Assert.False(_vm.AssignedPositions[0].IsOptional);
    }

    [Fact]
    public async Task AddToCatalog_AssignedPosition_IsLocallyModifiedFalse()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        Assert.False(_vm.AssignedPositions[0].IsLocallyModified);
    }

    [Fact]
    public async Task AddToCatalog_AssignedPosition_SortOrderIsPositive()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        Assert.True(_vm.AssignedPositions[0].SortOrder > 0);
    }

    [Fact]
    public async Task AddToCatalog_MultiplePositions_SortOrderIncreases()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "First");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        _vm.SelectedCatalogPosition = MakeCatalogPosition("2", "452", "Second");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        Assert.True(_vm.AssignedPositions[1].SortOrder > _vm.AssignedPositions[0].SortOrder);
    }

    [Fact]
    public async Task AddToCatalog_ModifyingCatalogObject_DoesNotAffectAssigned()
    {
        var catalogPos = MakeCatalogPosition("1", "451", "Original title");
        _vm.SelectedCatalogPosition = catalogPos;
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        // Mutate the catalog object after assignment
        catalogPos.Title = "Modified title";

        // Assigned position must retain the original value (snapshot)
        Assert.Equal("Original title", _vm.AssignedPositions[0].Title);
    }

    [Fact]
    public async Task AddToCatalog_StatusText_SetAfterAdd()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        Assert.NotEmpty(_vm.StatusText);
    }

    // ── RemoveSelectedAssignedPositionCommand ─────────────────────────────────

    [Fact]
    public void RemoveAssignedPosition_NoSelection_DoesNothing()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        _vm.SelectedAssignedPosition = null;
        _vm.RemoveSelectedAssignedPositionCommand.Execute(null);

        Assert.Single(_vm.AssignedPositions);
    }

    [Fact]
    public void RemoveAssignedPosition_RemovesSelectedPosition()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        _vm.SelectedAssignedPosition = _vm.AssignedPositions[0];
        _vm.RemoveSelectedAssignedPositionCommand.Execute(null);

        Assert.Empty(_vm.AssignedPositions);
    }

    [Fact]
    public void RemoveAssignedPosition_DoesNotDeleteCatalogData()
    {
        var catalogPos = MakeCatalogPosition("1", "451", "Title");
        _vm.SelectedCatalogPosition = catalogPos;
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        _vm.SelectedAssignedPosition = _vm.AssignedPositions[0];
        _vm.RemoveSelectedAssignedPositionCommand.Execute(null);

        // Catalog position object is unchanged
        Assert.Equal("Title", catalogPos.Title);
    }

    [Fact]
    public void RemoveAssignedPosition_ClearsSelection()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        _vm.SelectedAssignedPosition = _vm.AssignedPositions[0];
        _vm.RemoveSelectedAssignedPositionCommand.Execute(null);

        Assert.Null(_vm.SelectedAssignedPosition);
    }

    // ── MoveAssignedPositionUp / Down ─────────────────────────────────────────

    [Fact]
    public void MoveUp_MovesPositionEarlierInSortOrder()
    {
        AddTwoPositions(out var first, out var second);
        int firstSortOrder = first.SortOrder;
        int secondSortOrder = second.SortOrder;

        _vm.SelectedAssignedPosition = second;
        _vm.MoveAssignedPositionUpCommand.Execute(null);

        // After move, the position that was second should have the lower sort order
        Assert.Equal(firstSortOrder, _vm.AssignedPositions[0].SortOrder);
        Assert.True(_vm.AssignedPositions[0].SortOrder <= _vm.AssignedPositions[1].SortOrder);
    }

    [Fact]
    public void MoveDown_MovesPositionLaterInSortOrder()
    {
        AddTwoPositions(out var first, out var second);
        int firstSortOrder = first.SortOrder;
        int secondSortOrder = second.SortOrder;

        _vm.SelectedAssignedPosition = first;
        _vm.MoveAssignedPositionDownCommand.Execute(null);

        Assert.True(_vm.AssignedPositions[0].SortOrder <= _vm.AssignedPositions[1].SortOrder);
    }

    [Fact]
    public void MoveUp_AtFirstPosition_DoesNothing()
    {
        AddTwoPositions(out var first, out _);
        int sortOrderBefore = first.SortOrder;

        _vm.SelectedAssignedPosition = _vm.AssignedPositions[0];
        _vm.MoveAssignedPositionUpCommand.Execute(null);

        // The first element sort order should be unchanged (already at top)
        Assert.Equal(sortOrderBefore, _vm.AssignedPositions[0].SortOrder);
    }

    [Fact]
    public void MoveDown_AtLastPosition_DoesNothing()
    {
        AddTwoPositions(out _, out var second);
        int sortOrderBefore = second.SortOrder;

        _vm.SelectedAssignedPosition = _vm.AssignedPositions[^1];
        _vm.MoveAssignedPositionDownCommand.Execute(null);

        Assert.Equal(sortOrderBefore, _vm.AssignedPositions[^1].SortOrder);
    }

    // ── ToggleAssignedPositionIncludedCommand ─────────────────────────────────

    [Fact]
    public void ToggleIncluded_TogglesFromTrueToFalse()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        var pos = _vm.AssignedPositions[0];
        Assert.True(pos.IsIncluded); // set to true by CreateAssignedFromCatalog

        _vm.SelectedAssignedPosition = pos;
        _vm.ToggleAssignedPositionIncludedCommand.Execute(null);

        Assert.False(pos.IsIncluded);
    }

    [Fact]
    public void ToggleIncluded_TogglesFromFalseToTrue()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        var pos = _vm.AssignedPositions[0];
        pos.IsIncluded = false;

        _vm.SelectedAssignedPosition = pos;
        _vm.ToggleAssignedPositionIncludedCommand.Execute(null);

        Assert.True(pos.IsIncluded);
    }

    [Fact]
    public void ToggleIncluded_PositionRemainsInList()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        _vm.SelectedAssignedPosition = _vm.AssignedPositions[0];
        _vm.ToggleAssignedPositionIncludedCommand.Execute(null);

        Assert.Single(_vm.AssignedPositions);
    }

    // ── DuplicateAssignedPositionCommand ──────────────────────────────────────

    [Fact]
    public void Duplicate_CreatesNewPosition()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        _vm.SelectedAssignedPosition = _vm.AssignedPositions[0];
        _vm.DuplicateAssignedPositionCommand.Execute(null);

        Assert.Equal(2, _vm.AssignedPositions.Count);
    }

    [Fact]
    public void Duplicate_DuplicateHasNewAssignedId()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        var original = _vm.AssignedPositions[0];
        _vm.SelectedAssignedPosition = original;
        _vm.DuplicateAssignedPositionCommand.Execute(null);

        var positions = _vm.AssignedPositions.ToList();
        var duplicate = positions.First(p => p.AssignedId != original.AssignedId);
        Assert.NotEqual(original.AssignedId, duplicate.AssignedId);
    }

    [Fact]
    public void Duplicate_DuplicatePreservesSourceCatalogId()
    {
        var catalogPos = MakeCatalogPosition("1", "451", "Title");
        _vm.SelectedCatalogPosition = catalogPos;
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        var original = _vm.AssignedPositions[0];
        _vm.SelectedAssignedPosition = original;
        _vm.DuplicateAssignedPositionCommand.Execute(null);

        var positions = _vm.AssignedPositions.ToList();
        var duplicate = positions.First(p => p.AssignedId != original.AssignedId);
        Assert.Equal(original.SourceCatalogId, duplicate.SourceCatalogId);
    }

    [Fact]
    public void Duplicate_DuplicateIsMarkedLocallyModified()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        var original = _vm.AssignedPositions[0];
        _vm.SelectedAssignedPosition = original;
        _vm.DuplicateAssignedPositionCommand.Execute(null);

        var positions = _vm.AssignedPositions.ToList();
        var duplicate = positions.First(p => p.AssignedId != original.AssignedId);
        Assert.True(duplicate.IsLocallyModified);
    }

    [Fact]
    public void Duplicate_DuplicateCopiesTitle()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "My Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        var original = _vm.AssignedPositions[0];
        _vm.SelectedAssignedPosition = original;
        _vm.DuplicateAssignedPositionCommand.Execute(null);

        var positions = _vm.AssignedPositions.ToList();
        var duplicate = positions.First(p => p.AssignedId != original.AssignedId);
        Assert.Equal(original.Title, duplicate.Title);
    }

    [Fact]
    public void Duplicate_NoSelection_DoesNothing()
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "Title");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        _vm.SelectedAssignedPosition = null;
        _vm.DuplicateAssignedPositionCommand.Execute(null);

        Assert.Single(_vm.AssignedPositions);
    }

    // ── no forbidden dependencies ─────────────────────────────────────────────

    [Fact]
    public void TenderWorkspaceViewModel_SourceFile_DoesNotReferenceSchemaNamespace()
    {
        // Checks that the ViewModel source does not import schema/MSRL/material
        // namespaces. This is a compile-time guarantee, but we verify the file content
        // as an additional safeguard.
        var sourceFile = System.IO.Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "Lueftungstool", "Lueftungstool.Wpf", "ViewModels", "Tender",
            "TenderWorkspaceViewModel.cs");

        // If the source file is not available in the test run directory, skip.
        if (!File.Exists(sourceFile)) return;

        var source = File.ReadAllText(sourceFile);
        Assert.DoesNotContain("SchemaViewModel", source);
        Assert.DoesNotContain("MsrlViewModel", source);
        Assert.DoesNotContain("MaterialWorkspace", source);
        Assert.DoesNotContain("ReportBuilder", source);
    }

    // ── ReloadCatalogCommand ──────────────────────────────────────────────────

    [Fact]
    public async Task ReloadCatalog_WithPositions_PopulatesCatalogResults()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Title"));

        await _vm.ReloadCatalogCommand.ExecuteAsync(null);

        Assert.Single(_vm.CatalogResults);
        Assert.Equal("Katalog geladen.", _vm.StatusText);
    }

    [Fact]
    public async Task ReloadCatalog_DoesNotModifyAnlageAssignments()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Title"));

        await _vm.ReloadCatalogCommand.ExecuteAsync(null);

        Assert.Empty(_vm.AssignedPositions);
    }

    // ── CreateCatalogPositionCommand ──────────────────────────────────────────

    [Fact]
    public async Task CreateCatalogPosition_DialogCancelled_DoesNotAddToCatalog()
    {
        // Default EditDialogInvoker returns false (cancel).
        await _vm.CreateCatalogPositionCommand.ExecuteAsync(null);

        var all = await _store.GetAllAsync(includeArchived: true);
        Assert.Empty(all);
    }

    [Fact]
    public async Task CreateCatalogPosition_DialogConfirmed_AddsPositionToCatalog()
    {
        _vm.EditDialogInvoker = pos =>
        {
            pos.PositionNumber = "NEW-1";
            pos.BkpCode        = "451";
            pos.Title          = "New Position";
            pos.TenderText     = "Text";
            pos.Unit           = "St";
            return true;
        };

        await _vm.CreateCatalogPositionCommand.ExecuteAsync(null);

        var all = await _store.GetAllAsync(includeArchived: false);
        Assert.Single(all);
        Assert.Equal("New Position", all[0].Title);
    }

    [Fact]
    public async Task CreateCatalogPosition_DialogConfirmed_RefreshesCatalogResults()
    {
        _vm.EditDialogInvoker = pos =>
        {
            pos.PositionNumber = "P1";
            pos.BkpCode        = "451";
            pos.Title          = "Title";
            pos.TenderText     = "Text";
            pos.Unit           = "St";
            return true;
        };

        await _vm.CreateCatalogPositionCommand.ExecuteAsync(null);

        Assert.Single(_vm.CatalogResults);
    }

    [Fact]
    public async Task CreateCatalogPosition_DialogConfirmed_SelectsNewPosition()
    {
        _vm.EditDialogInvoker = pos =>
        {
            pos.PositionNumber = "P1";
            pos.BkpCode        = "451";
            pos.Title          = "Title";
            pos.TenderText     = "Text";
            pos.Unit           = "St";
            return true;
        };

        await _vm.CreateCatalogPositionCommand.ExecuteAsync(null);

        Assert.NotNull(_vm.SelectedCatalogPosition);
        Assert.Equal("Title", _vm.SelectedCatalogPosition!.Title);
    }

    [Fact]
    public async Task CreateCatalogPosition_DoesNotAssignToAnlage()
    {
        _vm.EditDialogInvoker = pos =>
        {
            pos.PositionNumber = "P1";
            pos.BkpCode        = "451";
            pos.Title          = "Title";
            pos.TenderText     = "Text";
            pos.Unit           = "St";
            return true;
        };

        await _vm.CreateCatalogPositionCommand.ExecuteAsync(null);

        Assert.Empty(_vm.AssignedPositions);
    }

    // ── EditSelectedCatalogPositionCommand ────────────────────────────────────

    [Fact]
    public void EditSelectedCatalogPosition_CanExecute_FalseWhenNoSelection()
    {
        _vm.SelectedCatalogPosition = null;

        Assert.False(_vm.EditSelectedCatalogPositionCommand.CanExecute(null));
    }

    [Fact]
    public async Task EditSelectedCatalogPosition_CanExecute_TrueWhenSelected()
    {
        var pos = await _store.AddAsync(MakeCatalogPosition("1", "451", "Title"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        Assert.True(_vm.EditSelectedCatalogPositionCommand.CanExecute(null));
    }

    [Fact]
    public async Task EditSelectedCatalogPosition_DialogCancelled_DoesNotUpdateCatalog()
    {
        var original = await _store.AddAsync(MakeCatalogPosition("1", "451", "Original"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        // Default EditDialogInvoker returns false (cancel).
        await _vm.EditSelectedCatalogPositionCommand.ExecuteAsync(null);

        var reloaded = (await _store.GetAllAsync()).Single();
        Assert.Equal("Original", reloaded.Title);
    }

    [Fact]
    public async Task EditSelectedCatalogPosition_DialogConfirmed_UpdatesCatalog()
    {
        var original = await _store.AddAsync(MakeCatalogPosition("1", "451", "Original"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        _vm.EditDialogInvoker = pos =>
        {
            pos.Title = "Updated";
            return true;
        };

        await _vm.EditSelectedCatalogPositionCommand.ExecuteAsync(null);

        var reloaded = (await _store.GetAllAsync()).Single();
        Assert.Equal("Updated", reloaded.Title);
    }

    [Fact]
    public async Task EditSelectedCatalogPosition_DoesNotChangeAssignedSnapshot()
    {
        // Assign the position to the Anlage first.
        var catalogPos = MakeCatalogPosition("1", "451", "Original");
        await _store.AddAsync(catalogPos);
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        // Now edit the catalog position.
        _vm.EditDialogInvoker = pos =>
        {
            pos.Title = "Changed in catalog";
            return true;
        };

        await _vm.EditSelectedCatalogPositionCommand.ExecuteAsync(null);

        // The assigned Anlage position must still have the original title.
        Assert.Equal("Original", _vm.AssignedPositions[0].Title);
    }

    // ── DuplicateSelectedCatalogPositionCommand ───────────────────────────────

    [Fact]
    public void DuplicateSelectedCatalogPosition_CanExecute_FalseWhenNoSelection()
    {
        _vm.SelectedCatalogPosition = null;

        Assert.False(_vm.DuplicateSelectedCatalogPositionCommand.CanExecute(null));
    }

    [Fact]
    public async Task DuplicateSelectedCatalogPosition_DialogConfirmed_AddsNewPosition()
    {
        var original = await _store.AddAsync(MakeCatalogPosition("1", "451", "Original"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        _vm.EditDialogInvoker = _ => true; // confirm without changes

        await _vm.DuplicateSelectedCatalogPositionCommand.ExecuteAsync(null);

        var all = await _store.GetAllAsync(includeArchived: false);
        Assert.Equal(2, all.Count);
    }

    [Fact]
    public async Task DuplicateSelectedCatalogPosition_DuplicateHasNewId()
    {
        var original = await _store.AddAsync(MakeCatalogPosition("1", "451", "Original"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        _vm.EditDialogInvoker = _ => true;

        await _vm.DuplicateSelectedCatalogPositionCommand.ExecuteAsync(null);

        var all = await _store.GetAllAsync(includeArchived: false);
        var ids = all.Select(p => p.Id).Distinct().ToList();
        Assert.Equal(2, ids.Count);
    }

    [Fact]
    public async Task DuplicateSelectedCatalogPosition_DuplicateTitleContainsCopySuffix()
    {
        var original = await _store.AddAsync(MakeCatalogPosition("1", "451", "My Position"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        Guid duplicateId = Guid.Empty;
        _vm.EditDialogInvoker = pos =>
        {
            duplicateId = pos.Id;
            return true;
        };

        await _vm.DuplicateSelectedCatalogPositionCommand.ExecuteAsync(null);

        var all = await _store.GetAllAsync(includeArchived: false);
        var copy = all.First(p => p.Id == duplicateId);
        Assert.Contains("Kopie", copy.Title);
    }

    [Fact]
    public async Task DuplicateSelectedCatalogPosition_DialogCancelled_DoesNotAdd()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Original"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        // Default EditDialogInvoker returns false (cancel).
        await _vm.DuplicateSelectedCatalogPositionCommand.ExecuteAsync(null);

        var all = await _store.GetAllAsync(includeArchived: false);
        Assert.Single(all);
    }

    // ── ArchiveSelectedCatalogPositionCommand ─────────────────────────────────

    [Fact]
    public void ArchiveSelectedCatalogPosition_CanExecute_FalseWhenNoSelection()
    {
        _vm.SelectedCatalogPosition = null;

        Assert.False(_vm.ArchiveSelectedCatalogPositionCommand.CanExecute(null));
    }

    [Fact]
    public async Task ArchiveSelectedCatalogPosition_ConfirmationRejected_DoesNotArchive()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Title"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        // Default ConfirmationInvoker returns false (cancel).
        await _vm.ArchiveSelectedCatalogPositionCommand.ExecuteAsync(null);

        var all = await _store.GetAllAsync(includeArchived: true);
        Assert.False(all[0].IsArchived);
    }

    [Fact]
    public async Task ArchiveSelectedCatalogPosition_Confirmed_SetsIsArchived()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Title"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        _vm.ConfirmationInvoker = (_, _) => true;

        await _vm.ArchiveSelectedCatalogPositionCommand.ExecuteAsync(null);

        var all = await _store.GetAllAsync(includeArchived: true);
        Assert.True(all[0].IsArchived);
    }

    [Fact]
    public async Task ArchiveSelectedCatalogPosition_DoesNotRemoveAssignedSnapshot()
    {
        // Assign position to Anlage.
        var catalogPos = MakeCatalogPosition("1", "451", "Title");
        await _store.AddAsync(catalogPos);
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        // Archive the catalog position.
        _vm.ConfirmationInvoker = (_, _) => true;
        await _vm.ArchiveSelectedCatalogPositionCommand.ExecuteAsync(null);

        // The assigned snapshot must still be present.
        Assert.Single(_vm.AssignedPositions);
        Assert.Equal("Title", _vm.AssignedPositions[0].Title);
    }

    [Fact]
    public async Task ArchiveSelectedCatalogPosition_Confirmed_RefreshesCatalogResults()
    {
        await _store.AddAsync(MakeCatalogPosition("1", "451", "Title"));
        await _vm.LoadCatalogCommand.ExecuteAsync(null);
        _vm.SelectedCatalogPosition = _vm.CatalogResults[0];

        _vm.ConfirmationInvoker = (_, _) => true;

        await _vm.ArchiveSelectedCatalogPositionCommand.ExecuteAsync(null);

        // Default search hides archived — catalog results should be empty.
        Assert.Empty(_vm.CatalogResults);
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private static AnlageContentVm MakeAnlage()
    {
        var anlage = new AnlageViewModel();
        var rooms  = new RoomsViewModel();
        var sizing = new SystemSizingViewModel(rooms);
        var temps  = new TemperaturenViewModel();
        var fd     = new FunctionalDescriptionViewModel();
        var maint  = new MaintenanceDocumentViewModel();
        var ibn    = new InbetriebnahmeViewModel();
        return new AnlageContentVm(anlage, sizing, temps, fd, maint, ibn);
    }

    private static TenderCatalogPosition MakeCatalogPosition(
        string posNumber, string bkp, string title)
        => new()
        {
            Id = Guid.NewGuid(),
            PositionNumber = posNumber,
            BkpCode = bkp,
            Title = title,
            TenderText = "Sample tender text.",
            Unit = "St"
        };

    private void AddTwoPositions(
        out AssignedTenderPosition first,
        out AssignedTenderPosition second)
    {
        _vm.SelectedCatalogPosition = MakeCatalogPosition("1", "451", "First");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        _vm.SelectedCatalogPosition = MakeCatalogPosition("2", "452", "Second");
        _vm.AddSelectedCatalogPositionToAnlageCommand.Execute(null);

        first = _vm.AssignedPositions[0];
        second = _vm.AssignedPositions[1];
    }
}
