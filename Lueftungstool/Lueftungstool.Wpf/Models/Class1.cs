namespace Lueftungstool.Wpf.Models;

public enum FeldArt { Text, Zahl, Prozent, Temperatur, Auswahl }

// DefaultValue + optional Choices (für ComboBox)
public record FeldDef(
    string Key,
    string Label,
    FeldArt Art,
    string? DefaultValue = null,
    string[]? Choices = null
);
