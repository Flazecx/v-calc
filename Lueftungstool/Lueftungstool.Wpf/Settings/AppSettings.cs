namespace Lueftungstool.Wpf.Settings;

public class AppSettings
{
    // --- Appearance ---
    /// <summary>UI theme: "light" | "dark" | "system". Empty string = derive from DarkMode (backward compat).</summary>
    public string ThemeMode { get; set; } = "";

    /// <summary>Legacy bool — kept so old settings.json files without ThemeMode deserialize correctly.</summary>
    public bool DarkMode { get; set; } = false;

    public string PrimaryColor    { get; set; } = "#1A3A6B";
    public string AccentColor     { get; set; } = "#C8500A";
    public string BackgroundColor { get; set; } = "#F0F2F5";

    /// <summary>Globaler UI-Zoom (0.8–1.1, 1.0 = 100 %). Für kleine Laptop-Bildschirme.</summary>
    public double UiScale { get; set; } = 1.0;

    // --- General / Files ---
    /// <summary>0 = disabled.</summary>
    public int    AutosaveIntervalMinutes  { get; set; } = 10;
    public string DefaultProjectDirectory { get; set; } = "";
    public string DefaultExportDirectory  { get; set; } = "";

    // --- Output / Report ---
    public string FirmaName      { get; set; } = "";
    public string BearbeiterName { get; set; } = "";
    public string Adresse        { get; set; } = "";
    public string Phone          { get; set; } = "";
    public string Email          { get; set; } = "";
    public string LogoPfad       { get; set; } = "";

    // --- Localization ---
    /// <summary>UI language: "system" | "de" | "en"</summary>
    public string Language { get; set; } = "system";

    // --- Benutzer ---
    /// <summary>
    /// Anzeigename der Person, die mit dem Programm arbeitet. Wird auf jede Änderung
    /// im Änderungsprotokoll gestempelt. Leer = Fallback über <see cref="EffectiveBenutzerName"/>.
    /// </summary>
    public string BenutzerName { get; set; } = "";

    /// <summary>
    /// Effektiver Benutzername für das Änderungsprotokoll: <see cref="BenutzerName"/>,
    /// sonst <see cref="BearbeiterName"/>, sonst das Windows-Konto.
    /// </summary>
    public string EffectiveBenutzerName =>
        !string.IsNullOrWhiteSpace(BenutzerName)     ? BenutzerName.Trim()
      : !string.IsNullOrWhiteSpace(BearbeiterName)   ? BearbeiterName.Trim()
      : Environment.UserName;
}
