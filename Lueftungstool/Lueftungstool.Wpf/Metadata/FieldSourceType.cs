namespace Lueftungstool.Wpf.Metadata;

/// <summary>Describes how a field's value originates.</summary>
public enum FieldSourceType
{
    /// <summary>Value is entered directly by the user.</summary>
    ManualInput,

    /// <summary>Value is calculated from other fields and must not be edited directly.</summary>
    Derived,

    /// <summary>Ownership or derivation is unclear; present for historical/legacy reasons.</summary>
    Legacy,
}
