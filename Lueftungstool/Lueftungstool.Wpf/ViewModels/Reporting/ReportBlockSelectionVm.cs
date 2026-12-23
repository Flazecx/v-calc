using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

public partial class ReportBlockSelectionVm : ObservableObject
{
    public ReportBlockId Id { get; }
    public string Title { get; }

    /// <summary>Gruppe für die Anzeige im Report-Dialog (z. B. „Auslegung", „Schall").</summary>
    public string Category { get; }

    [ObservableProperty] private bool isSelected;

    public ReportBlockSelectionVm(ReportBlockId id, string title, string category, bool selected = true)
    {
        Id = id;
        Title = title;
        Category = category;
        IsSelected = selected;
    }
}
