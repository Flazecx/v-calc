namespace Lueftungstool.Core.Domain.Tender;

/// <summary>
/// Shared constants for LV-style tender price placeholder defaults.
/// </summary>
public static class TenderPricePlaceholder
{
    /// <summary>Default dotted-line placeholder used for unit price and total price fields.</summary>
    public const string Default = "...............";

    /// <summary>Amount placeholder used for chapter total, Anlage total, and cost summary lines.</summary>
    public const string Amount = "Fr. ....................";
}
