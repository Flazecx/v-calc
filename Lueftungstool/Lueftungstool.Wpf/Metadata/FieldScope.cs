namespace Lueftungstool.Wpf.Metadata;

/// <summary>Indicates whether a field belongs to the whole project or a single Anlage.</summary>
public enum FieldScope
{
    /// <summary>Field is shared across all Anlagen in the project (e.g. ProjektName, Standort).</summary>
    Project,

    /// <summary>Field belongs to a single ventilation system (Anlage).</summary>
    Anlage,
}
