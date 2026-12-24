using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ------------------------------------------------------------
    // Luftaufbereitungsgerät: dunkelgraues Gehäuse-Rechteck im Schema.
    // Trennt "im Gerät" (innerhalb) von "ausserhalb" (Fühler/Klappen im Kanal).
    // Frei verschieb-/skalierbar (Ziehpunkte), pro Anlage persistiert.
    // ------------------------------------------------------------

    [ObservableProperty] private bool geraetRahmenVisible = true;
    [ObservableProperty] private double geraetX;
    [ObservableProperty] private double geraetY;
    [ObservableProperty] private double geraetWidth;
    [ObservableProperty] private double geraetHeight;

    // Fühler liegen ausserhalb des Gehäuses auf der Spur → bei Housing-Verschiebung/-Skalierung
    // (horizontal) neu positionieren, damit sie aussen bleiben.
    partial void OnGeraetXChanged(double value) => RebuildSensorPositions();
    partial void OnGeraetWidthChanged(double value) => RebuildSensorPositions();

    // Die Reglerreihe steht über dem Gehäuse, die Signallinien meiden seinen Rahmen.
    partial void OnGeraetYChanged(double value) => RegelkreiseNachfuehren();
    partial void OnGeraetHeightChanged(double value) => RegelkreiseNachfuehren();
    partial void OnGeraetRahmenVisibleChanged(bool value) => RegelkreiseNachfuehren();

    private const double GeraetMinWidth = 60;
    private const double GeraetMinHeight = 40;
    private const double GeraetCanvasWidth = 1300;   // = Schema-Canvas-Breite
    private const double GeraetCanvasHeight = 200;   // = Schema-Canvas-Höhe
    private const double GeraetFitPadding = 24;      // Rand um die Apparatekette
    private const double WrgMsrlHoehe = 60;          // MSRL-Symbole über der Wärmerückgewinnung

    /// <summary>
    /// Legt das Gehäuse-Rechteck um die aktuelle Apparatekette (inkl. WRG).
    /// Ohne <paramref name="force"/> nur, wenn noch keine Grösse gesetzt ist
    /// (frisches/altes Projekt) — eine vom User gezogene Grösse bleibt erhalten.
    /// </summary>
    public void InitGeraetRahmenDefault(bool force = false)
    {
        if (!force && GeraetWidth > 0) return;

        double left = double.MaxValue, top = double.MaxValue;
        double right = double.MinValue, bottom = double.MinValue;

        foreach (var d in Devices)
        {
            // Ventilator/Filter tragen oben einen gespreizten Δp-Bügel → dessen Oberkante (inkl.
            // Höhenstaffelung) mit einrechnen, damit das Gehäuse die Bügel umschliesst.
            double devTop = d.Typ is ApparatTyp.Ventilator or ApparatTyp.Filter
                ? d.Y - (SpanHeightAboveTrack + SpanStagger)
                : d.Y;

            left = Math.Min(left, d.X);
            top = Math.Min(top, devTop);
            right = Math.Max(right, d.X + d.Width);
            bottom = Math.Max(bottom, d.Y + d.Height);
        }

        if (WrgEnabled && WrgWidth > 0)
        {
            left = Math.Min(left, WrgX);
            top = Math.Min(top, WrgY - WrgMsrlHoehe); // Antrieb und Δp-Wächter darüber
            right = Math.Max(right, WrgX + WrgWidth);
            bottom = Math.Max(bottom, WrgY + WrgHeight);
        }

        if (right <= left || bottom <= top)
        {
            // Keine Apparate vorhanden: nur auf ausdrückliche Anforderung ein mittiges Default.
            if (!force) return;
            GeraetX = 220; GeraetY = 18; GeraetWidth = 860; GeraetHeight = 168;
            return;
        }

        double x = Math.Max(0, left - GeraetFitPadding);
        double y = Math.Max(-SchemaTopPad, top - GeraetFitPadding); // darf ins obere Polster (Δp-Bügel)
        double r = Math.Min(GeraetCanvasWidth, right + GeraetFitPadding);
        double b = Math.Min(GeraetCanvasHeight, bottom + GeraetFitPadding);

        GeraetX = x;
        GeraetY = y;
        GeraetWidth = Math.Max(GeraetMinWidth, r - x);
        GeraetHeight = Math.Max(GeraetMinHeight, b - y);
    }

    /// <summary>
    /// Lässt das Gehäuse nach rechts mitwachsen, wenn Apparate nachgerückt sind. Nur, wenn es die
    /// Apparate vorher rechts umschloss – ein bewusst enger gezogener Rahmen bleibt, wie er ist.
    /// </summary>
    /// <param name="rechtsVorher">Rechte Kante des äussersten Apparats vor dem Nachrücken.</param>
    private void WeiteGeraetRahmenNachRechts(double rechtsVorher)
    {
        if (GeraetWidth <= 0 || Devices.Count == 0)
            return;

        double rechtsNachher = Devices.Max(d => d.X + d.Width);
        double zuwachs = rechtsNachher - rechtsVorher;
        if (zuwachs <= 0 || GeraetX + GeraetWidth < rechtsVorher)
            return;

        GeraetWidth = Math.Min(GeraetCanvasWidth - GeraetX, GeraetWidth + zuwachs);
    }

    /// <summary>
    /// Lässt das Gehäuse nach links mitwachsen, wenn auf einer Spur links des Geräts Apparate
    /// dazukommen. Wie rechts nur, wenn es die Apparate vorher links umschloss.
    /// </summary>
    /// <param name="linksVorher">Linke Kante des äussersten Apparats vorher; <c>null</c> = es gab keinen.</param>
    private void WeiteGeraetRahmenNachLinks(double? linksVorher)
    {
        if (GeraetWidth <= 0 || linksVorher is not { } vorher || GeraetX > vorher)
            return;

        double links = Math.Max(0, Devices.Min(d => d.X) - GeraetFitPadding);
        if (links >= GeraetX)
            return;

        double rechts = GeraetX + GeraetWidth;
        GeraetX = links;
        GeraetWidth = rechts - links;
    }

    /// <summary>Rahmen neu um die aktuelle Apparatekette legen (Button/Befehl).</summary>
    [RelayCommand]
    private void GeraetRahmenAutoFit() => InitGeraetRahmenDefault(force: true);

    /// <summary>
    /// Verschiebt/skaliert das Rechteck anhand eines Ziehpunkts (<paramref name="handle"/>:
    /// Move, L, R, T, B, TL, TR, BL, BR). Deltas sind in Canvas-/Inhaltskoordinaten.
    /// </summary>
    public void ApplyGeraetDrag(string handle, double dx, double dy)
    {
        double x = GeraetX, y = GeraetY;
        double right = x + GeraetWidth, bottom = y + GeraetHeight;

        // Oben darf der Rahmen ins obere Polster (negativ) gezogen werden, damit die über den
        // Apparaten sitzenden Differenzdruckwächter mit umschlossen werden (sonst ragen sie oben raus).
        const double minTop = -SchemaTopPad;

        if (handle == "Move")
        {
            double nx = Math.Clamp(x + dx, 0, GeraetCanvasWidth - GeraetWidth);
            double ny = Math.Clamp(y + dy, minTop, GeraetCanvasHeight - GeraetHeight);
            GeraetX = nx;
            GeraetY = ny;
            return;
        }

        bool movedLeft = false, movedRight = false, movedTop = false, movedBottom = false;
        switch (handle)
        {
            case "L":  x += dx;                   movedLeft = true; break;
            case "R":  right += dx;               movedRight = true; break;
            case "T":  y += dy;                   movedTop = true; break;
            case "B":  bottom += dy;              movedBottom = true; break;
            case "TL": x += dx; y += dy;          movedLeft = true; movedTop = true; break;
            case "TR": right += dx; y += dy;      movedRight = true; movedTop = true; break;
            case "BL": x += dx; bottom += dy;     movedLeft = true; movedBottom = true; break;
            case "BR": right += dx; bottom += dy; movedRight = true; movedBottom = true; break;
            default: return;
        }

        // Nur die jeweils gezogene Kante gegen die feste Gegenkante (und den Canvas-Rand)
        // begrenzen — so bleibt die Mindestgrösse gewahrt, ohne dass Clamp-Grenzen kippen
        // (min > max), wenn man eine Kante weit über die andere hinauszieht.
        if (movedLeft)   x = Math.Clamp(x, 0, right - GeraetMinWidth);
        if (movedRight)  right = Math.Clamp(right, x + GeraetMinWidth, GeraetCanvasWidth);
        if (movedTop)    y = Math.Clamp(y, minTop, bottom - GeraetMinHeight);
        if (movedBottom) bottom = Math.Clamp(bottom, y + GeraetMinHeight, GeraetCanvasHeight);

        GeraetX = x;
        GeraetY = y;
        GeraetWidth = right - x;
        GeraetHeight = bottom - y;
    }
}
