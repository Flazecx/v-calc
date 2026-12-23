namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Ein Eintrag in der PLZ-Ortslookup-Tabelle.
/// </summary>
public sealed record PlzEntry(string Land, string Plz, string Ort);
