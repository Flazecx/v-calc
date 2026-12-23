namespace Lueftungstool.Wpf.Metadata;

/// <summary>Controls where a field is surfaced in the application.</summary>
[Flags]
public enum FieldVisibility
{
    None = 0,

    /// <summary>Field value appears in the generated PDF/report output.</summary>
    Report = 1,

    /// <summary>Field is shown as an editable or read-only control in the UI.</summary>
    Ui = 2,

    /// <summary>Field appears in both report and UI.</summary>
    Both = Report | Ui,
}
