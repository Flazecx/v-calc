using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Services.Schema;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ── Floor Plan Properties ────────────────────────────────────────────────

    [ObservableProperty] private bool floorPlanVisible;
    [ObservableProperty] private double floorPlanScalePixelsPerMm = 1.0;
    [ObservableProperty] private double floorPlanOffsetX;
    [ObservableProperty] private double floorPlanOffsetY;
    [ObservableProperty] private double floorPlanOpacity = 0.3;
    [ObservableProperty] private string? floorPlanFilePath;
    [ObservableProperty] private ImportedFloorPlan? floorPlan;

    /// <summary>Lines to render on the floor plan canvas layer.</summary>
    public ObservableCollection<FloorPlanLine> FloorPlanLines { get; } = new();

    /// <summary>Texts to render on the floor plan canvas layer.</summary>
    public ObservableCollection<FloorPlanText> FloorPlanTexts { get; } = new();

    // ── Commands ─────────────────────────────────────────────────────────────

    [RelayCommand]
    private void ImportFloorPlan()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Grundriss-DXF importieren",
            Filter = "DXF-Dateien (*.dxf)|*.dxf|Alle Dateien (*.*)|*.*",
            CheckFileExists = true
        };

        if (dlg.ShowDialog() != true) return;

        try
        {
            var service = new DxfImportService();
            var plan = service.Import(dlg.FileName);

            FloorPlan = plan;
            FloorPlanFilePath = dlg.FileName;
            FloorPlanVisible = true;

            // Auto-calculate scale to fit canvas (900 px wide)
            if (plan.OriginalWidthMm > 0)
                FloorPlanScalePixelsPerMm = 880.0 / plan.OriginalWidthMm;

            RefreshFloorPlanVisuals();
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "DXF-Import fehlgeschlagen: {File}", dlg.FileName);
        }
    }

    [RelayCommand]
    private void RemoveFloorPlan()
    {
        FloorPlan = null;
        FloorPlanFilePath = null;
        FloorPlanVisible = false;
        FloorPlanLines.Clear();
        FloorPlanTexts.Clear();
    }

    /// <summary>
    /// Stellt die Grundriss-Hinterlegung aus persistierten Werten wieder her (Projekt-Laden).
    /// Die Geometrie wird aus der DXF am gespeicherten Pfad re-importiert. Fehlt die Datei
    /// oder schlägt der Import fehl, bleiben Pfad und Darstellungsparameter erhalten
    /// (kein stiller Datenverlust beim nächsten Speichern) — nur die Anzeige entfällt.
    /// </summary>
    internal void RestoreFloorPlan(
        string? dxfPath, double scalePixelsPerMm,
        double offsetX, double offsetY, double opacity, bool visible)
    {
        FloorPlan = null;
        FloorPlanLines.Clear();
        FloorPlanTexts.Clear();

        FloorPlanFilePath = string.IsNullOrWhiteSpace(dxfPath) ? null : dxfPath;
        FloorPlanScalePixelsPerMm = scalePixelsPerMm > 0 ? scalePixelsPerMm : 1.0;
        FloorPlanOffsetX = offsetX;
        FloorPlanOffsetY = offsetY;
        FloorPlanOpacity = opacity;
        FloorPlanVisible = visible && FloorPlanFilePath != null;

        if (FloorPlanFilePath is null) return;

        try
        {
            if (System.IO.File.Exists(FloorPlanFilePath))
            {
                FloorPlan = new DxfImportService().Import(FloorPlanFilePath);
                RefreshFloorPlanVisuals();
            }
            else
            {
                Serilog.Log.Warning("Schema-Grundriss-DXF nicht gefunden: {File}", FloorPlanFilePath);
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Schema-Grundriss konnte nicht geladen werden: {File}", FloorPlanFilePath);
        }
    }

    partial void OnFloorPlanScalePixelsPerMmChanged(double value) => RefreshFloorPlanVisuals();
    partial void OnFloorPlanOffsetXChanged(double value) => RefreshFloorPlanVisuals();
    partial void OnFloorPlanOffsetYChanged(double value) => RefreshFloorPlanVisuals();

    private void RefreshFloorPlanVisuals()
    {
        FloorPlanLines.Clear();
        FloorPlanTexts.Clear();

        if (FloorPlan is null) return;

        // Compute bounding box offset to normalize coordinates
        double minX = double.MaxValue, minY = double.MaxValue;
        foreach (var line in FloorPlan.Lines)
        {
            if (line.X1 < minX) minX = line.X1;
            if (line.X2 < minX) minX = line.X2;
            if (line.Y1 < minY) minY = line.Y1;
            if (line.Y2 < minY) minY = line.Y2;
        }
        if (minX == double.MaxValue) { minX = 0; minY = 0; }

        var scale = FloorPlanScalePixelsPerMm;
        var ox = FloorPlanOffsetX;
        var oy = FloorPlanOffsetY;

        // Canvas height for Y-flip (DXF Y-up → WPF Y-down)
        var canvasH = FloorPlan.OriginalHeightMm * scale;

        foreach (var line in FloorPlan.Lines)
        {
            FloorPlanLines.Add(new FloorPlanLine(
                (line.X1 - minX) * scale + ox,
                canvasH - (line.Y1 - minY) * scale + oy,
                (line.X2 - minX) * scale + ox,
                canvasH - (line.Y2 - minY) * scale + oy,
                line.Layer));
        }

        foreach (var text in FloorPlan.Texts)
        {
            FloorPlanTexts.Add(new FloorPlanText(
                (text.X - minX) * scale + ox,
                canvasH - (text.Y - minY) * scale + oy,
                text.Content, text.Height * scale, text.Layer));
        }
    }
}
