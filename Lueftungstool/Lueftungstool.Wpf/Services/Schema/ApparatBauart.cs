namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>
/// Bauart-Untertypen für Apparate, die rechnerisch derselbe <see cref="Models.ApparatTyp"/> sind,
/// aber unterschiedliche Symbole haben. Die Bauart wird als Geräte-Parameter
/// <c>bauart</c> persistiert; sie steuert das Symbol (<see cref="HvacSymbolGeometry.GetSymbol"/>)
/// und beim Befeuchter zusätzlich adiabat/Dampf (<see cref="IsDampf"/>).
/// </summary>
public static class ApparatBauart
{
    public const string ParamKey = "bauart";

    // ── Befeuchter ────────────────────────────────────────────────────────────
    public const string Luftwaescher          = "Luftwäscher";
    public const string LuftwaescherGleich2   = "Luftwäscher Gleichlauf 2-fach";
    public const string LuftwaescherGegen2    = "Luftwäscher Gegenlauf 2-fach";
    public const string Dampfbefeuchter       = "Dampfbefeuchter";
    public const string Mattenbefeuchter      = "Mattenbefeuchter";

    public static readonly string[] BefeuchterBauarten =
    {
        Luftwaescher, LuftwaescherGleich2, LuftwaescherGegen2, Dampfbefeuchter, Mattenbefeuchter,
    };
    public const string BefeuchterDefault = Luftwaescher;

    // ── Filter ────────────────────────────────────────────────────────────────
    public const string Elektrofilter   = "Elektrofilter";
    public const string Feinstaubfilter = "Feinstaubfilter";
    public const string Fettfilter      = "Fettfilter";

    public static readonly string[] FilterBauarten =
    {
        Elektrofilter, Feinstaubfilter, Fettfilter,
    };
    public const string FilterDefault = Feinstaubfilter;

    /// <summary>
    /// Liefert true, wenn die Befeuchter-Bauart eine Dampfbefeuchtung ist (isotherm),
    /// sonst false (adiabate Befeuchtung, h = const). Robust gegen Alt-Werte/Teilstrings.
    /// </summary>
    public static bool IsDampf(string? bauart) =>
        !string.IsNullOrWhiteSpace(bauart) &&
        bauart.Contains("Dampf", System.StringComparison.OrdinalIgnoreCase);
}
