using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Core.Export;
using Lueftungstool.Wpf.Persistence.Tender;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Lueftungstool.Wpf.ViewModels.Tender;

/// <summary>
/// ViewModel for the per-Anlage tender workspace (Ausschreibung tab).
/// <para>
/// Provides catalog search, manual assignment of catalog positions to an Anlage,
/// and management (remove, reorder, toggle, duplicate) of the assigned positions.
/// </para>
/// <para>
/// This ViewModel is strictly manual-input only. It does not read, infer, or suggest
/// positions from schema, MSRL, material, calculation, or any other project data source.
/// </para>
/// </summary>
public partial class TenderWorkspaceViewModel : ObservableObject
{
    private readonly AnlageContentVm _anlage;
    private readonly TenderCatalogStore _catalogStore;

    // ── observable state ──────────────────────────────────────────────────────

    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private TenderCatalogPosition? _selectedCatalogPosition;
    [ObservableProperty] private AssignedTenderPosition? _selectedAssignedPosition;
    [ObservableProperty] private bool _includeArchivedCatalogPositions;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusText = "";

    /// <summary>
    /// Search results from the global tender catalog.
    /// Populated by <see cref="LoadCatalogCommand"/> and <see cref="SearchCatalogCommand"/>.
    /// </summary>
    public ObservableCollection<TenderCatalogPosition> CatalogResults { get; } = new();

    /// <summary>
    /// Tender positions assigned to the active Anlage.
    /// Directly references <see cref="AnlageContentVm.TenderPositions"/>.
    /// </summary>
    public ObservableCollection<AssignedTenderPosition> AssignedPositions => _anlage.TenderPositions;

    // ── constructor ───────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new <see cref="TenderWorkspaceViewModel"/> for the given Anlage context.
    /// </summary>
    /// <param name="anlage">The active Anlage whose tender positions will be managed.</param>
    /// <param name="catalogStore">The global tender catalog store.</param>
    public TenderWorkspaceViewModel(AnlageContentVm anlage, TenderCatalogStore catalogStore)
    {
        _anlage = anlage ?? throw new ArgumentNullException(nameof(anlage));
        _catalogStore = catalogStore ?? throw new ArgumentNullException(nameof(catalogStore));
    }

    // ── dialog delegates (replaceable for testing) ────────────────────────────

    /// <summary>
    /// Invoked when a catalog position needs to be created or edited via a dialog.
    /// The delegate receives the position to edit (which it may mutate in-place),
    /// and returns <c>true</c> if the user confirmed the change, <c>false</c> if cancelled.
    /// Default returns <c>false</c> (no-op). Set by production code to open the real dialog.
    /// </summary>
    public Func<TenderCatalogPosition, bool> EditDialogInvoker { get; set; } = _ => false;

    /// <summary>
    /// Invoked to show a yes/no confirmation dialog.
    /// Returns <c>true</c> if the user confirmed, <c>false</c> if cancelled.
    /// Default returns <c>false</c> (no-op). Set by production code to show a real dialog.
    /// </summary>
    public Func<string, string, bool> ConfirmationInvoker { get; set; } = (_, _) => false;

    // ── commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Loads all catalog positions (respecting <see cref="IncludeArchivedCatalogPositions"/>)
    /// into <see cref="CatalogResults"/>. Does not modify Anlage assignments.
    /// </summary>
    [RelayCommand]
    private async Task LoadCatalogAsync()
    {
        await ExecuteLoadCatalogAsync();
    }

    /// <summary>
    /// Reloads all catalog positions. Functionally identical to
    /// <see cref="LoadCatalogCommand"/> — provided as a distinct command for the
    /// "Neu laden" button in the catalog toolbar.
    /// </summary>
    [RelayCommand]
    private async Task ReloadCatalogAsync()
    {
        await ExecuteLoadCatalogAsync();
    }

    /// <summary>Core implementation shared by LoadCatalog and ReloadCatalog.</summary>
    private async Task ExecuteLoadCatalogAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusText = "";

        try
        {
            var positions = await _catalogStore.GetAllAsync(
                includeArchived: IncludeArchivedCatalogPositions);

            CatalogResults.Clear();
            foreach (var p in positions)
                CatalogResults.Add(p);

            StatusText = "Katalog geladen.";
        }
        catch (Exception ex)
        {
            CatalogResults.Clear();
            StatusText = $"Fehler beim Laden des Ausschreibungskatalogs: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Searches the catalog using <see cref="SearchText"/> and populates <see cref="CatalogResults"/>.
    /// Delegates to <see cref="TenderCatalogStore.SearchAsync"/> which is case-insensitive
    /// and searches all text fields. Does not touch project data or Anlage assignments.
    /// </summary>
    [RelayCommand]
    private async Task SearchCatalogAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusText = "";

        try
        {
            var positions = await _catalogStore.SearchAsync(
                query: SearchText,
                includeArchived: IncludeArchivedCatalogPositions);

            CatalogResults.Clear();
            foreach (var p in positions)
                CatalogResults.Add(p);

            StatusText = positions.Count == 1
                ? "1 Position gefunden."
                : $"{positions.Count} Positionen gefunden.";
        }
        catch (Exception ex)
        {
            CatalogResults.Clear();
            StatusText = $"Fehler beim Laden des Ausschreibungskatalogs: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Opens the edit dialog for a new empty catalog position.
    /// If the user confirms, saves via <see cref="TenderCatalogStore.AddAsync"/> and reloads.
    /// Does not automatically assign the new position to the Anlage.
    /// </summary>
    [RelayCommand]
    private async Task CreateCatalogPositionAsync()
    {
        var newPosition = new TenderCatalogPosition();

        if (!EditDialogInvoker(newPosition)) return;

        try
        {
            await _catalogStore.AddAsync(newPosition);
            await ExecuteLoadCatalogAsync();
            SelectedCatalogPosition = CatalogResults.FirstOrDefault(p => p.Id == newPosition.Id);
            StatusText = "Neue Katalogposition erstellt.";
        }
        catch (Exception ex)
        {
            StatusText = $"Fehler beim Erstellen der Katalogposition: {ex.Message}";
        }
    }

    /// <summary>
    /// Opens the edit dialog for the currently selected catalog position.
    /// If the user confirms, saves changes via <see cref="TenderCatalogStore.UpdateAsync"/>.
    /// Does not update already-assigned Anlage positions (those are snapshots).
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanActOnSelectedCatalogPosition))]
    private async Task EditSelectedCatalogPositionAsync()
    {
        if (SelectedCatalogPosition is null) return;

        var working = CloneCatalogPosition(SelectedCatalogPosition);

        if (!EditDialogInvoker(working)) return;

        try
        {
            await _catalogStore.UpdateAsync(working);
            var id = working.Id;
            await ExecuteLoadCatalogAsync();
            SelectedCatalogPosition = CatalogResults.FirstOrDefault(p => p.Id == id);
            StatusText = "Katalogposition aktualisiert.";
        }
        catch (Exception ex)
        {
            StatusText = $"Fehler beim Aktualisieren der Katalogposition: {ex.Message}";
        }
    }

    /// <summary>
    /// Creates a copy of <see cref="SelectedCatalogPosition"/> with a new <c>Id</c>,
    /// opens the edit dialog for the copy, and saves via <see cref="TenderCatalogStore.AddAsync"/>
    /// if the user confirms. Does not duplicate assigned Anlage positions.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanActOnSelectedCatalogPosition))]
    private async Task DuplicateSelectedCatalogPositionAsync()
    {
        if (SelectedCatalogPosition is null) return;

        var copy = CloneCatalogPosition(SelectedCatalogPosition);
        copy.Id            = Guid.NewGuid();
        copy.Title         = copy.Title + " (Kopie)";
        copy.PositionNumber = copy.PositionNumber + "-K";
        copy.CreatedUtc    = default; // will be set by AddAsync
        copy.ModifiedUtc   = default;

        if (!EditDialogInvoker(copy)) return;

        try
        {
            await _catalogStore.AddAsync(copy);
            await ExecuteLoadCatalogAsync();
            SelectedCatalogPosition = CatalogResults.FirstOrDefault(p => p.Id == copy.Id);
            StatusText = "Katalogposition dupliziert.";
        }
        catch (Exception ex)
        {
            StatusText = $"Fehler beim Duplizieren der Katalogposition: {ex.Message}";
        }
    }

    /// <summary>
    /// Archives <see cref="SelectedCatalogPosition"/> after confirmation.
    /// Does not remove any Anlage snapshot positions that were already assigned.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanActOnSelectedCatalogPosition))]
    private async Task ArchiveSelectedCatalogPositionAsync()
    {
        if (SelectedCatalogPosition is null) return;

        const string message =
            "Soll diese Katalogposition archiviert werden?\n" +
            "Bereits zugewiesene Anlagenpositionen bleiben unverändert.";

        if (!ConfirmationInvoker(message, "Archivieren")) return;

        try
        {
            var id = SelectedCatalogPosition.Id;
            await _catalogStore.ArchiveAsync(id);
            await ExecuteLoadCatalogAsync();
            StatusText = "Katalogposition archiviert.";
        }
        catch (Exception ex)
        {
            StatusText = $"Fehler beim Archivieren der Katalogposition: {ex.Message}";
        }
    }

    /// <summary>
    /// Creates a snapshot copy of <see cref="SelectedCatalogPosition"/> and appends it
    /// to the active Anlage's assigned tender positions.
    /// The new position has a stable <c>SortOrder</c> of <c>max + 10</c>.
    /// This command is a no-op when no catalog position is selected.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanAddSelectedCatalogPosition))]
    private void AddSelectedCatalogPositionToAnlage()
    {
        if (SelectedCatalogPosition is null) return;

        int nextSortOrder = AssignedPositions.Count > 0
            ? GetMaxSortOrder() + 10
            : 10;

        var assigned = AssignedTenderPosition.CreateAssignedFromCatalog(
            SelectedCatalogPosition,
            nextSortOrder);

        _anlage.AddTenderPosition(assigned);
        StatusText = "Position zur Anlage hinzugefügt.";
    }

    private bool CanAddSelectedCatalogPosition() => SelectedCatalogPosition is not null;

    /// <summary>
    /// Removes <see cref="SelectedAssignedPosition"/> from the active Anlage.
    /// Does not delete the original catalog position.
    /// This command is a no-op when no assigned position is selected.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanActOnSelectedAssignedPosition))]
    private void RemoveSelectedAssignedPosition()
    {
        if (SelectedAssignedPosition is null) return;

        _anlage.RemoveTenderPosition(SelectedAssignedPosition.AssignedId);
        SelectedAssignedPosition = null;
        StatusText = "Position aus Anlage entfernt.";
    }

    /// <summary>
    /// Moves <see cref="SelectedAssignedPosition"/> one step earlier in the sort order.
    /// This command is a no-op when no assigned position is selected or when it is already first.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanActOnSelectedAssignedPosition))]
    private void MoveAssignedPositionUp()
    {
        if (SelectedAssignedPosition is null) return;

        var index = AssignedPositions.IndexOf(SelectedAssignedPosition);
        if (index <= 0) return;

        SwapSortOrders(index, index - 1);

        // Keep the collection sorted by the updated SortOrder values.
        RebuildSortedCollection();
    }

    /// <summary>
    /// Moves <see cref="SelectedAssignedPosition"/> one step later in the sort order.
    /// This command is a no-op when no assigned position is selected or when it is already last.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanActOnSelectedAssignedPosition))]
    private void MoveAssignedPositionDown()
    {
        if (SelectedAssignedPosition is null) return;

        var index = AssignedPositions.IndexOf(SelectedAssignedPosition);
        if (index < 0 || index >= AssignedPositions.Count - 1) return;

        SwapSortOrders(index, index + 1);

        RebuildSortedCollection();
    }

    /// <summary>
    /// Toggles <see cref="AssignedTenderPosition.IsIncluded"/> on
    /// <see cref="SelectedAssignedPosition"/>. The position stays in the Anlage list.
    /// This command is a no-op when no assigned position is selected.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanActOnSelectedAssignedPosition))]
    private void ToggleAssignedPositionIncluded()
    {
        if (SelectedAssignedPosition is null) return;

        SelectedAssignedPosition.IsIncluded = !SelectedAssignedPosition.IsIncluded;
    }

    /// <summary>
    /// Duplicates <see cref="SelectedAssignedPosition"/> and inserts the copy immediately
    /// after the original. The duplicate has a new <see cref="AssignedTenderPosition.AssignedId"/>,
    /// is marked <see cref="AssignedTenderPosition.IsLocallyModified"/>, and receives a
    /// <c>SortOrder</c> between the original and the next position.
    /// This command is a no-op when no assigned position is selected.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanActOnSelectedAssignedPosition))]
    private void DuplicateAssignedPosition()
    {
        if (SelectedAssignedPosition is null) return;

        var original = SelectedAssignedPosition;
        var originalIndex = AssignedPositions.IndexOf(original);

        // Determine sort order for the duplicate: midpoint between this and the next,
        // or original + 5 if there is no next position.
        int duplicateSortOrder;
        if (originalIndex >= 0 && originalIndex < AssignedPositions.Count - 1)
        {
            var next = AssignedPositions[originalIndex + 1];
            int gap = next.SortOrder - original.SortOrder;
            duplicateSortOrder = gap > 1
                ? original.SortOrder + gap / 2
                : original.SortOrder + 5;
        }
        else
        {
            duplicateSortOrder = original.SortOrder + 5;
        }

        var duplicate = new AssignedTenderPosition
        {
            AssignedId        = Guid.NewGuid(),
            SourceCatalogId   = original.SourceCatalogId,
            PositionNumber    = original.PositionNumber,
            BkpCode           = original.BkpCode,
            NpkChapterHint    = original.NpkChapterHint,
            Title             = original.Title,
            TenderText        = original.TenderText,
            InternalRemarks   = original.InternalRemarks,
            PrintRemarks      = original.PrintRemarks,
            Quantity          = original.Quantity,
            Unit              = original.Unit,
            SortOrder         = duplicateSortOrder,
            IsIncluded        = original.IsIncluded,
            IsOptional        = original.IsOptional,
            IsLocallyModified = true
        };

        _anlage.AddTenderPosition(duplicate);
        RebuildSortedCollection();

        SelectedAssignedPosition = duplicate;
    }

    // ── GAEB-Export ───────────────────────────────────────────────────────────

    /// <summary>
    /// Exportiert die enthaltenen Positionen als GAEB DA XML 3.2, Phase 83
    /// (X83 = Angebotsaufforderung: LV ohne Preise für die AVA-Software des Bieters).
    /// </summary>
    [RelayCommand]
    private void ExportGaeb()
    {
        if (!AssignedPositions.Any(p => p.IsIncluded))
        {
            StatusText = "GAEB-Export: keine aktiven Positionen vorhanden.";
            return;
        }

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "GAEB DA XML exportieren",
            Filter = "GAEB DA XML Phase 83 (*.x83)|*.x83|Alle Dateien (*.*)|*.*",
            FileName = SanitizeFileName($"{_anlage.Title}_LV") + ".x83",
            DefaultExt = ".x83",
        };
        Services.StartOrdner.FuerExport(dlg);
        if (dlg.ShowDialog() != true) return;

        try
        {
            // Projektname aus den projektweiten Infos (im Inbetriebnahme-Modul injiziert).
            var projektName = _anlage.Inbetriebnahme.ProjectInfo?.ProjektName ?? "";

            var doc = GaebX83Exporter.BuildDocument(
                AssignedPositions,
                new GaebExportOptions(
                    ProjectName: projektName,
                    BoqName: _anlage.Title));

            doc.Save(dlg.FileName);
            StatusText = $"GAEB-Datei erstellt: {dlg.FileName}";
        }
        catch (Exception ex)
        {
            StatusText = $"GAEB-Export fehlgeschlagen: {ex.Message}";
            Serilog.Log.Warning(ex, "GAEB-Export fehlgeschlagen: {File}", dlg.FileName);
        }
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in System.IO.Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }

    // ── CanExecute helpers ────────────────────────────────────────────────────

    private bool CanActOnSelectedAssignedPosition() => SelectedAssignedPosition is not null;
    private bool CanActOnSelectedCatalogPosition()  => SelectedCatalogPosition is not null;

    // ── property change overrides (notify CanExecute) ─────────────────────────

    partial void OnSelectedCatalogPositionChanged(TenderCatalogPosition? value)
    {
        AddSelectedCatalogPositionToAnlageCommand.NotifyCanExecuteChanged();
        EditSelectedCatalogPositionCommand.NotifyCanExecuteChanged();
        DuplicateSelectedCatalogPositionCommand.NotifyCanExecuteChanged();
        ArchiveSelectedCatalogPositionCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedAssignedPositionChanged(AssignedTenderPosition? value)
    {
        RemoveSelectedAssignedPositionCommand.NotifyCanExecuteChanged();
        MoveAssignedPositionUpCommand.NotifyCanExecuteChanged();
        MoveAssignedPositionDownCommand.NotifyCanExecuteChanged();
        ToggleAssignedPositionIncludedCommand.NotifyCanExecuteChanged();
        DuplicateAssignedPositionCommand.NotifyCanExecuteChanged();
    }

    // ── private helpers ───────────────────────────────────────────────────────

    private int GetMaxSortOrder()
    {
        int max = 0;
        foreach (var p in AssignedPositions)
        {
            if (p.SortOrder > max)
                max = p.SortOrder;
        }
        return max;
    }

    private void SwapSortOrders(int indexA, int indexB)
    {
        var posA = AssignedPositions[indexA];
        var posB = AssignedPositions[indexB];
        (posA.SortOrder, posB.SortOrder) = (posB.SortOrder, posA.SortOrder);
    }

    /// <summary>
    /// Re-sorts <see cref="AssignedPositions"/> in-place by <c>SortOrder</c> after a move or
    /// duplicate operation, preserving <see cref="SelectedAssignedPosition"/>.
    /// </summary>
    private void RebuildSortedCollection()
    {
        var selected = SelectedAssignedPosition;

        // Collect a sorted snapshot.
        var sorted = new System.Collections.Generic.List<AssignedTenderPosition>(AssignedPositions);
        sorted.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));

        // Rebuild the observable collection in sorted order.
        AssignedPositions.Clear();
        foreach (var p in sorted)
            AssignedPositions.Add(p);

        // Restore selection (collection Clear clears it on some UIs).
        SelectedAssignedPosition = selected;
    }

    /// <summary>
    /// Creates a shallow copy of a <see cref="TenderCatalogPosition"/>.
    /// Used by Edit and Duplicate commands to avoid mutating the original
    /// until the user confirms the changes.
    /// </summary>
    private static TenderCatalogPosition CloneCatalogPosition(TenderCatalogPosition source)
        => new()
        {
            Id              = source.Id,
            PositionNumber  = source.PositionNumber,
            BkpCode         = source.BkpCode,
            NpkChapterHint  = source.NpkChapterHint,
            Title           = source.Title,
            TenderText      = source.TenderText,
            InternalRemarks = source.InternalRemarks,
            PrintRemarks    = source.PrintRemarks,
            Unit            = source.Unit,
            DefaultQuantity = source.DefaultQuantity,
            Tags            = new List<string>(source.Tags),
            IsFavorite      = source.IsFavorite,
            IsArchived      = source.IsArchived,
            CreatedUtc      = source.CreatedUtc,
            ModifiedUtc     = source.ModifiedUtc,
        };
}
