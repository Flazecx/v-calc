namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Indicates whether a <see cref="ChangeImpactEntry"/> is a direct consequence of
/// the user action or an indirect / derived side-effect produced by the rebuild pipeline.
/// </summary>
public enum ChangeImpactCausality
{
    /// <summary>
    /// The change is a direct consequence of the triggering user action
    /// (e.g. a new component mapped from an activated Regeltechnik flag).
    /// </summary>
    Direct,

    /// <summary>
    /// The change is an indirect / derived consequence produced by downstream
    /// rebuild logic (e.g. a new IO point generated because a component was added).
    /// </summary>
    Indirect,
}
