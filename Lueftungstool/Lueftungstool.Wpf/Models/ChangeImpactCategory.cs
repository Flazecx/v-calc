namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Classifies the functional domain that a <see cref="ChangeImpactEntry"/> belongs to.
/// </summary>
public enum ChangeImpactCategory
{
    /// <summary>A component in the plant component registry was affected.</summary>
    Component,

    /// <summary>An I/O point in the MSRL list was affected.</summary>
    Io,

    /// <summary>A function text block in the Funktionsbeschrieb was affected.</summary>
    FunctionText,

    /// <summary>A safety-related item (e.g. frost protection, fire damper) was affected.</summary>
    Safety,

    /// <summary>A maintenance-related item or interval was affected.</summary>
    Maintenance,

    /// <summary>A commissioning-related item (Inbetriebnahme) was affected.</summary>
    Commissioning,
}
