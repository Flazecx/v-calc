using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Lueftungstool.Wpf.Views.Controls;

/// <summary>
/// Zeichnungsblatt als Hintergrundebene: Papierfläche, Konstruktionsraster,
/// Zeichnungsrahmen und Schriftfeld.
/// </summary>
/// <remarks>
/// <para>
/// Der DXF-Export zeichnet Rahmen und Schriftfeld längst
/// (<c>DxfExportService.ExportZeichnungsrahmen</c> / <c>ExportSchriftfeld</c>),
/// auf dem Bildschirm gab es beides nicht. Dieses Control schliesst die Lücke, damit
/// Bildschirm und Export dieselbe Sprache sprechen.
/// </para>
/// <para>
/// Rein zeichnend (<see cref="OnRender"/>), Vorbild <c>FanSequenceDiagramControl</c>.
/// Immer <c>IsHitTestVisible="False"</c> setzen — die Ebene liegt unter allem.
/// </para>
/// </remarks>
public class SchematicSheet : FrameworkElement
{
    // ── Flächen und Linien ───────────────────────────────────────────────────

    public static readonly DependencyProperty PaperBrushProperty = Reg(nameof(PaperBrush), Brushes.White);
    public static readonly DependencyProperty GridBrushProperty = Reg(nameof(GridBrush), Brushes.Gainsboro);
    public static readonly DependencyProperty FrameBrushProperty = Reg(nameof(FrameBrush), Brushes.Gray);
    public static readonly DependencyProperty InkBrushProperty = Reg(nameof(InkBrush), Brushes.Black);
    public static readonly DependencyProperty InkSecondaryBrushProperty = Reg(nameof(InkSecondaryBrush), Brushes.Gray);

    public Brush PaperBrush { get => (Brush)GetValue(PaperBrushProperty); set => SetValue(PaperBrushProperty, value); }
    public Brush GridBrush { get => (Brush)GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }
    public Brush FrameBrush { get => (Brush)GetValue(FrameBrushProperty); set => SetValue(FrameBrushProperty, value); }
    public Brush InkBrush { get => (Brush)GetValue(InkBrushProperty); set => SetValue(InkBrushProperty, value); }
    public Brush InkSecondaryBrush { get => (Brush)GetValue(InkSecondaryBrushProperty); set => SetValue(InkSecondaryBrushProperty, value); }

    // ── Schriftfeld ──────────────────────────────────────────────────────────

    public static readonly DependencyProperty ProjektProperty = Reg(nameof(Projekt), (string?)null);
    public static readonly DependencyProperty AnlageProperty = Reg(nameof(Anlage), (string?)null);
    public static readonly DependencyProperty SchrankProperty = Reg(nameof(Schrank), (string?)null);
    public static readonly DependencyProperty StandortProperty = Reg(nameof(Standort), (string?)null);
    public static readonly DependencyProperty BlattTitelProperty = Reg(nameof(BlattTitel), "Anschlussübersicht");
    public static readonly DependencyProperty KennzahlProperty = Reg(nameof(Kennzahl), (string?)null);
    public static readonly DependencyProperty DatumProperty = Reg(nameof(Datum), (string?)null);

    public string? Projekt { get => (string?)GetValue(ProjektProperty); set => SetValue(ProjektProperty, value); }
    public string? Anlage { get => (string?)GetValue(AnlageProperty); set => SetValue(AnlageProperty, value); }
    public string? Schrank { get => (string?)GetValue(SchrankProperty); set => SetValue(SchrankProperty, value); }
    public string? Standort { get => (string?)GetValue(StandortProperty); set => SetValue(StandortProperty, value); }
    public string? BlattTitel { get => (string?)GetValue(BlattTitelProperty); set => SetValue(BlattTitelProperty, value); }

    /// <summary>Freie Kennzahl rechts unten, z. B. „42 Anschlüsse".</summary>
    public string? Kennzahl { get => (string?)GetValue(KennzahlProperty); set => SetValue(KennzahlProperty, value); }

    public string? Datum { get => (string?)GetValue(DatumProperty); set => SetValue(DatumProperty, value); }

    public static readonly DependencyProperty MonoFontFamilyProperty =
        Reg(nameof(MonoFontFamily), new FontFamily("Cascadia Mono, Consolas, monospace"));

    public FontFamily MonoFontFamily
    {
        get => (FontFamily)GetValue(MonoFontFamilyProperty);
        set => SetValue(MonoFontFamilyProperty, value);
    }

    public static readonly DependencyProperty ShowGridProperty = Reg(nameof(ShowGrid), true);
    public bool ShowGrid { get => (bool)GetValue(ShowGridProperty); set => SetValue(ShowGridProperty, value); }

    /// <summary>Abstand des Zeichnungsrahmens zur Blattkante.</summary>
    public static readonly DependencyProperty FrameMarginProperty = Reg(nameof(FrameMargin), 20.0);

    public double FrameMargin
    {
        get => (double)GetValue(FrameMarginProperty);
        set => SetValue(FrameMarginProperty, value);
    }

    private static DependencyProperty Reg<T>(string name, T standard) =>
        DependencyProperty.Register(name, typeof(T), typeof(SchematicSheet),
            new FrameworkPropertyMetadata(standard, FrameworkPropertyMetadataOptions.AffectsRender));

    // ── Maße ─────────────────────────────────────────────────────────────────

    /// <summary>Feines Konstruktionsraster; jede fünfte Linie wird betont.</summary>
    private const double RasterFein = 10;
    private const int RasterBetonungJede = 5;

    /// <summary>
    /// Maße des Plankopfs. <see cref="Services.Elektro.SchrankLayout"/> hält unten
    /// Platz dafür frei (<c>SchriftfeldReserveHoehe</c>) — beide Werte müssen
    /// zusammenpassen, sonst schieben sich Knoten über den Plankopf.
    /// </summary>
    public const double FeldBreite = 336;
    public const double FeldZeile = 16;
    public const double FeldPadding = 7;

    /// <summary>Höhe des Plankopfs bei voll belegten Zeilen (Kopfzeile + 4 Datenzeilen).</summary>
    public const double FeldHoeheMax = FeldZeile * 5 + 2 * FeldPadding;

    private const double FeldLabelBreite = 66;
    private const double SchriftGroesse = 10;

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        // Haarlinien sollen den globalen UI-Zoom (0.8–1.1) überleben und dürfen
        // nicht unter ein sichtbares Minimum fallen.
        var rasterPen = Frozen(GridBrush, 0.6);
        var rasterPenBetont = Frozen(GridBrush, 0.9);
        var rahmenPen = Frozen(FrameBrush, 1.2);
        var feldPen = Frozen(FrameBrush, 0.9);

        dc.DrawRectangle(PaperBrush, null, new Rect(0, 0, w, h));

        double rand = Math.Max(0, FrameMargin);
        var innen = new Rect(rand, rand,
            Math.Max(0, w - 2 * rand), Math.Max(0, h - 2 * rand));
        if (innen.Width <= 0 || innen.Height <= 0) return;

        if (ShowGrid)
        {
            dc.PushClip(new RectangleGeometry(innen));
            DrawRaster(dc, innen, rasterPen, rasterPenBetont);
            dc.Pop();
        }

        dc.DrawRectangle(null, rahmenPen, innen);

        DrawSchriftfeld(dc, innen, feldPen);
    }

    private static void DrawRaster(DrawingContext dc, Rect innen, Pen fein, Pen betont)
    {
        // Am Rahmen ausgerichtet, damit das Raster nicht angeschnitten wirkt.
        int i = 0;
        for (double x = innen.Left; x <= innen.Right + 0.1; x += RasterFein, i++)
        {
            var pen = i % RasterBetonungJede == 0 ? betont : fein;
            dc.DrawLine(pen, new Point(x, innen.Top), new Point(x, innen.Bottom));
        }

        i = 0;
        for (double y = innen.Top; y <= innen.Bottom + 0.1; y += RasterFein, i++)
        {
            var pen = i % RasterBetonungJede == 0 ? betont : fein;
            dc.DrawLine(pen, new Point(innen.Left, y), new Point(innen.Right, y));
        }
    }

    private void DrawSchriftfeld(DrawingContext dc, Rect innen, Pen pen)
    {
        var zeilen = new List<(string Label, string? Wert)>
        {
            ("PROJEKT",  Projekt),
            ("ANLAGE",   Anlage),
            ("SCHRANK",  Schrank),
            ("STANDORT", Standort),
        };
        zeilen.RemoveAll(z => string.IsNullOrWhiteSpace(z.Wert));

        // Kopfzeile mit Blatttitel plus die belegten Datenzeilen.
        double hoehe = FeldZeile * (zeilen.Count + 1) + 2 * FeldPadding;
        double breite = Math.Min(FeldBreite, innen.Width);
        if (hoehe > innen.Height) return;

        var feld = new Rect(innen.Right - breite, innen.Bottom - hoehe, breite, hoehe);

        dc.DrawRectangle(PaperBrush, pen, feld);

        double y = feld.Top + FeldPadding;

        // Kopfzeile: Titel links, Datum rechts.
        DrawText(dc, (BlattTitel ?? "").ToUpperInvariant(),
            new Point(feld.Left + FeldPadding, y), InkBrush, SchriftGroesse + 0.5, fett: true);
        if (!string.IsNullOrWhiteSpace(Datum))
            DrawTextRechts(dc, Datum!, new Point(feld.Right - FeldPadding, y), InkSecondaryBrush, SchriftGroesse);
        y += FeldZeile;

        dc.DrawLine(pen, new Point(feld.Left, y - 2), new Point(feld.Right, y - 2));

        foreach (var (label, wert) in zeilen)
        {
            DrawText(dc, label, new Point(feld.Left + FeldPadding, y), InkSecondaryBrush, SchriftGroesse - 1);
            DrawText(dc, wert!, new Point(feld.Left + FeldPadding + FeldLabelBreite, y),
                InkBrush, SchriftGroesse, maxBreite: breite - FeldLabelBreite - 2 * FeldPadding);
            y += FeldZeile;
        }

        if (!string.IsNullOrWhiteSpace(Kennzahl))
            DrawTextRechts(dc, Kennzahl!, new Point(feld.Right - FeldPadding, feld.Bottom - FeldZeile - FeldPadding + 1),
                InkSecondaryBrush, SchriftGroesse);
    }

    private void DrawText(DrawingContext dc, string text, Point at, Brush brush,
        double groesse, bool fett = false, double? maxBreite = null)
    {
        var ft = Format(text, groesse, fett, brush);
        if (maxBreite is { } m && m > 0) ft.MaxTextWidth = m;
        ft.MaxLineCount = 1;
        ft.Trimming = TextTrimming.CharacterEllipsis;
        dc.DrawText(ft, at);
    }

    private void DrawTextRechts(DrawingContext dc, string text, Point rechtsOben, Brush brush, double groesse)
    {
        var ft = Format(text, groesse, false, brush);
        dc.DrawText(ft, new Point(rechtsOben.X - ft.WidthIncludingTrailingWhitespace, rechtsOben.Y));
    }

    private FormattedText Format(string text, double groesse, bool fett, Brush brush) =>
        new(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(MonoFontFamily, FontStyles.Normal,
                fett ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            groesse,
            brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static Pen Frozen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }
}
