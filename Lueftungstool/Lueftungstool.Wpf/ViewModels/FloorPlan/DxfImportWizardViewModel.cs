using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.FloorPlan;
using Lueftungstool.Wpf.Services.Schema;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.FloorPlan;

public partial class DxfImportWizardViewModel : ObservableObject
{
    private IFloorPlanImportService _importService = new DxfImportService();
    private ImportedFloorPlan? _importedPlan;

    // ── Step Navigation ──────────────────────────────────────────────────────

    [ObservableProperty] private int currentStep;
    public int StepCount => 2;
    public int StepNumber => CurrentStep + 1;
    public bool CanGoBack => CurrentStep > 0;
    public bool CanGoNext => CurrentStep < StepCount - 1 && StepIsValid;
    public bool CanFinish => CurrentStep == StepCount - 1;

    public string StepTitle => CurrentStep switch
    {
        0 => "Datei auswählen (DXF/PDF)",
        1 => "Massstab & Einheiten",
        _ => ""
    };

    private bool StepIsValid => CurrentStep switch
    {
        0 => !string.IsNullOrEmpty(FilePath),
        _ => true
    };

    partial void OnCurrentStepChanged(int value)
    {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoNext));
        OnPropertyChanged(nameof(CanFinish));
        OnPropertyChanged(nameof(StepTitle));
        OnPropertyChanged(nameof(StepNumber));
    }

    // ── Step 0: File Selection ───────────────────────────────────────────────

    [ObservableProperty] private string? filePath;
    public ObservableCollection<FloorPlanLine> PreviewLines { get; } = new();
    [ObservableProperty] private double previewCanvasWidth;
    [ObservableProperty] private double previewCanvasHeight;
    [ObservableProperty] private double previewStrokeThickness = 1.0;

    partial void OnFilePathChanged(string? value)
    {
        OnPropertyChanged(nameof(CanGoNext));
        if (!string.IsNullOrEmpty(value))
            LoadPreview(value);
    }

    [RelayCommand]
    private void BrowseFile()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Grundriss importieren (DXF / PDF)",
            Filter = "Grundriss-Dateien (*.dxf;*.pdf)|*.dxf;*.pdf|DXF-Dateien (*.dxf)|*.dxf"
                     + "|PDF-Dateien (*.pdf)|*.pdf|Alle Dateien (*.*)|*.*",
            CheckFileExists = true
        };

        if (dlg.ShowDialog() == true)
            FilePath = dlg.FileName;
    }

    private void LoadPreview(string path)
    {
        try
        {
            // Importer anhand der Dateiendung wählen (DXF oder PDF).
            _importService = FloorPlanImporters.For(path);
            _importedPlan = _importService.Import(path);

            double minX = double.MaxValue, minY = double.MaxValue;
            foreach (var line in _importedPlan.Lines)
            {
                if (line.X1 < minX) minX = line.X1;
                if (line.X2 < minX) minX = line.X2;
                if (line.Y1 < minY) minY = line.Y1;
                if (line.Y2 < minY) minY = line.Y2;
            }
            if (minX == double.MaxValue) { minX = 0; minY = 0; }

            var w = _importedPlan.OriginalWidthMm;
            var h = _importedPlan.OriginalHeightMm;
            PreviewCanvasWidth = w > 0 ? w : 1;
            PreviewCanvasHeight = h > 0 ? h : 1;
            PreviewStrokeThickness = Math.Max(w, h) * 0.002;

            PreviewLines.Clear();
            foreach (var line in _importedPlan.Lines)
            {
                PreviewLines.Add(new FloorPlanLine(
                    line.X1 - minX, h - (line.Y1 - minY),
                    line.X2 - minX, h - (line.Y2 - minY),
                    line.Layer));
            }

            PreviewWidthM = w / 1000.0;
            PreviewHeightM = h / 1000.0;

            // Auto-detect drawing units from the DXF header and pre-select the scale.
            var unit = _importService.DetectUnits(path);
            UnitScaleToMm = unit.ScaleToMm;
            DetectedUnitInfo = unit.Recognized
                ? $"Aus Datei erkannt: {unit.UnitName}"
                : unit.UnitName;

            // Massstab-Auto-Vorschlag aus dem Plankopf, wenn die Datei keine realen
            // Einheiten kennt (PDF, einheitenloses DXF). Reale Plan-PDFs sind oft
            // verkleinert exportiert (z. B. 105-cm-Blatt → 105-mm-PDF): der beschriftete
            // Massstab 1:50 wäre dann effektiv 1:500 — das errät kein Nutzer.
            if (!unit.Recognized)
            {
                var planTexts = _importedPlan.Texts
                    .Select(t => new TextLabel2D(t.X, t.Y, t.Content, t.Height, t.Layer))
                    .ToList();
                var suggestion = PlanScaleSuggester.Suggest(planTexts, w, h, unit.ScaleToMm);
                if (suggestion != null)
                {
                    UnitScaleToMm = suggestion.UnitScaleToMm;
                    DetectedUnitInfo = $"{suggestion.Explanation} — bitte prüfen";
                }
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "DXF-Preview fehlgeschlagen: {File}", path);
        }
    }

    // ── Step 1: Scale & Units ────────────────────────────────────────────────

    [ObservableProperty] private double unitScaleToMm = 1.0;
    [ObservableProperty] private double previewWidthM;
    [ObservableProperty] private double previewHeightM;
    [ObservableProperty] private string detectedUnitInfo = "";

    public double ScaledWidthM => PreviewWidthM * UnitScaleToMm;
    public double ScaledHeightM => PreviewHeightM * UnitScaleToMm;

    partial void OnUnitScaleToMmChanged(double value)
    {
        OnPropertyChanged(nameof(ScaledWidthM));
        OnPropertyChanged(nameof(ScaledHeightM));
    }

    // ── Navigation Commands ──────────────────────────────────────────────────

    [RelayCommand]
    private void GoBack()
    {
        if (CurrentStep > 0)
            CurrentStep--;
    }

    [RelayCommand]
    private void GoNext()
    {
        if (CurrentStep < StepCount - 1)
            CurrentStep++;
    }

    // ── Result ───────────────────────────────────────────────────────────────

    public ImportedFloorPlan? ImportedPlan => _importedPlan;
}
