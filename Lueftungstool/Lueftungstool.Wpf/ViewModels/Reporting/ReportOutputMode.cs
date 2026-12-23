namespace Lueftungstool.Wpf.ViewModels.Reporting;

/// <summary>
/// Controls how the PDF output is generated when multiple Anlagen are selected.
/// </summary>
public enum ReportOutputMode
{
    /// <summary>Generate a single PDF for the currently active Anlage only.</summary>
    CurrentAnlageOnly,

    /// <summary>Generate a single combined PDF for all selected Anlagen.</summary>
    SelectedAnlagenCombinedPdf,

    /// <summary>Generate a separate PDF file for each selected Anlage into a target folder.</summary>
    SelectedAnlagenSeparatePdfs,
}
