using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

/// <summary>
/// Wraps an <see cref="AnlageContentVm"/> for display in the Anlage-selection list of the report dialog.
/// </summary>
public partial class ReportAnlageSelectionVm : ObservableObject
{
    /// <summary>The underlying Anlage ViewModel.</summary>
    public AnlageContentVm AnlageVm { get; }

    /// <summary>Display name of the Anlage (mirrors <see cref="AnlageContentVm.Title"/>).</summary>
    public string AnlageName => AnlageVm.Title;

    /// <summary>Whether this Anlage is selected for report output.</summary>
    [ObservableProperty] private bool isSelected;

    public ReportAnlageSelectionVm(AnlageContentVm anlageVm, bool selected = false)
    {
        AnlageVm = anlageVm;
        IsSelected = selected;
    }
}
