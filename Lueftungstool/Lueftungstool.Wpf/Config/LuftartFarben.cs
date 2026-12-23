using System.Windows.Media;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Config;

/// <summary>
/// Die Farben der vier Luftarten – ein Satz für alle Darstellungen: Schema, DXF, h-x-Diagramm
/// (klassisch und modern), Leitungsnetz, Druckverlauf und Bericht.
/// </summary>
/// <remarks>
/// <para>
/// Früher hatte jede Ansicht ihren eigenen Satz; dieselbe Abluft war je nach Ort gelb, orange
/// oder ocker – und das Orange lag neben jenem der Umluft. Massgebend sind jetzt die Farben, die
/// das Schema und der DXF-Export schon immer verwenden.
/// </para>
/// <para>
/// Die beiden Webansichten (<c>hx-diagram.html</c>, <c>leitungsnetz-3d.html</c>) können diese
/// Klasse nicht lesen und tragen die Werte selbst; ein Test hält sie gleich.
/// </para>
/// </remarks>
public static class LuftartFarben
{
    /// <summary>Aussenluft – grün (0xRRGGBB).</summary>
    public const int Aussenluft = 0x006400;

    /// <summary>Zuluft – rot (0xRRGGBB).</summary>
    public const int Zuluft = 0xEE0000;

    /// <summary>Abluft – gelb (0xRRGGBB).</summary>
    public const int Abluft = 0xFFB90F;

    /// <summary>Fortluft – braun (0xRRGGBB).</summary>
    public const int Fortluft = 0x8B4513;

    // Für App.xaml (BrushAUL/ZUL/ABL/FOL)
    public static Color FarbeAussenluft { get; } = AlsFarbe(Aussenluft);
    public static Color FarbeZuluft { get; } = AlsFarbe(Zuluft);
    public static Color FarbeAbluft { get; } = AlsFarbe(Abluft);
    public static Color FarbeFortluft { get; } = AlsFarbe(Fortluft);

    private static readonly Brush _aussenluft = AlsPinsel(FarbeAussenluft);
    private static readonly Brush _zuluft = AlsPinsel(FarbeZuluft);
    private static readonly Brush _abluft = AlsPinsel(FarbeAbluft);
    private static readonly Brush _fortluft = AlsPinsel(FarbeFortluft);

    /// <summary>Farbe einer Luftart als Zahl 0xRRGGBB.</summary>
    public static int Rgb(Medium medium) => medium switch
    {
        Medium.Aussenluft => Aussenluft,
        Medium.Zuluft => Zuluft,
        Medium.Abluft => Abluft,
        _ => Fortluft
    };

    /// <summary>Farbe einer Luftart als «#RRGGBB» – so, wie die Webansichten sie erwarten.</summary>
    public static string Hex(Medium medium) => $"#{Rgb(medium):X6}";

    /// <summary>Pinsel einer Luftart (eingefroren).</summary>
    public static Brush Pinsel(Medium medium) => medium switch
    {
        Medium.Aussenluft => _aussenluft,
        Medium.Zuluft => _zuluft,
        Medium.Abluft => _abluft,
        _ => _fortluft
    };

    private static Color AlsFarbe(int rgb)
        => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static Brush AlsPinsel(Color farbe)
    {
        var pinsel = new SolidColorBrush(farbe);
        pinsel.Freeze();
        return pinsel;
    }
}
