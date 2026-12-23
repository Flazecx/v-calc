using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.PressureLoss;
using System;

namespace Lueftungstool.Wpf.ViewModels;

public enum DuctCalcMode
{
    Dimensionieren,
    Pruefen
}

public partial class QuickDuctSizerViewModel : ObservableObject
{
    [ObservableProperty] private DuctCalcMode mode = DuctCalcMode.Dimensionieren;
    [ObservableProperty] private DuctShape shape = DuctShape.Rectangular;

    // Eingaben
    [ObservableProperty] private double vdotM3h = 500;
    [ObservableProperty] private double targetVelocityMps = 4.0;
    [ObservableProperty] private double maxAspectRatio = 4.0;

    // Prüf-Modus: User gibt Maße vor
    [ObservableProperty] private double widthMm = 300;
    [ObservableProperty] private double heightMm = 200;
    [ObservableProperty] private double diameterMm = 200;

    // Randbedingungen
    [ObservableProperty] private double airTempC = 20.0;
    [ObservableProperty] private double altitudeM = 400.0;
    [ObservableProperty] private double roughnessMm = 0.15;

    // Ergebnisse
    [ObservableProperty] private string resultDimension = "";
    [ObservableProperty] private double resultVelocityMps;
    [ObservableProperty] private double resultDpPerM;
    [ObservableProperty] private double resultReynolds;
    [ObservableProperty] private double resultVMaxRecommended;
    [ObservableProperty] private string resultAssessment = "";
    [ObservableProperty] private double resultAreaM2;
    [ObservableProperty] private double resultDhM;

    public bool IsRectangular => Shape == DuctShape.Rectangular;
    public bool IsCircular => Shape == DuctShape.Circular;
    public bool IsDimensionMode => Mode == DuctCalcMode.Dimensionieren;
    public bool IsCheckMode => Mode == DuctCalcMode.Pruefen;

    partial void OnModeChanged(DuctCalcMode value)
    {
        OnPropertyChanged(nameof(IsDimensionMode));
        OnPropertyChanged(nameof(IsCheckMode));
        Calculate();
    }

    partial void OnShapeChanged(DuctShape value)
    {
        OnPropertyChanged(nameof(IsRectangular));
        OnPropertyChanged(nameof(IsCircular));
        Calculate();
    }

    partial void OnVdotM3hChanged(double value) => Calculate();
    partial void OnTargetVelocityMpsChanged(double value) => Calculate();
    partial void OnMaxAspectRatioChanged(double value) => Calculate();
    partial void OnWidthMmChanged(double value) => Calculate();
    partial void OnHeightMmChanged(double value) => Calculate();
    partial void OnDiameterMmChanged(double value) => Calculate();
    partial void OnAirTempCChanged(double value) => Calculate();
    partial void OnAltitudeMChanged(double value) => Calculate();
    partial void OnRoughnessMmChanged(double value) => Calculate();

    public void Calculate()
    {
        if (VdotM3h <= 0) { ClearResults(); return; }

        var rho = DuctPressureLoss.AirDensityKgPerM3(AltitudeM, AirTempC);
        var nu_m2s = DuctPressureLoss.KinematicViscosityMm2s(AltitudeM, AirTempC) * 1e-6;
        ResultVMaxRecommended = DuctPressureLoss.VelocityMaxMps(VdotM3h);

        double area, dh;

        if (Mode == DuctCalcMode.Dimensionieren)
        {
            var type = Shape == DuctShape.Rectangular ? DuctItemType.Kanal : DuctItemType.Rohr;
            var proposal = DuctSizing.Suggest(VdotM3h, TargetVelocityMps, type, MaxAspectRatio);
            if (proposal is null) { ClearResults(); return; }

            if (Shape == DuctShape.Rectangular)
            {
                var wMm = (int)(proposal.WidthM * 1000);
                var hMm = (int)(proposal.HeightM * 1000);
                ResultDimension = $"{wMm} × {hMm} mm";
                WidthMm = wMm;
                HeightMm = hMm;
                area = proposal.ActualAreaM2;
                dh = DuctPressureLoss.HydraulicDiameterM(DuctItemType.Kanal, area, proposal.WidthM, proposal.HeightM, 0);
            }
            else
            {
                var dMm = (int)(proposal.DiameterM * 1000);
                ResultDimension = $"Ø {dMm} mm";
                DiameterMm = dMm;
                area = proposal.ActualAreaM2;
                dh = proposal.DiameterM;
            }
        }
        else
        {
            if (Shape == DuctShape.Rectangular)
            {
                var w = WidthMm / 1000.0;
                var h = HeightMm / 1000.0;
                area = DuctPressureLoss.AreaM2(DuctItemType.Kanal, w, h, 0);
                dh = DuctPressureLoss.HydraulicDiameterM(DuctItemType.Kanal, area, w, h, 0);
                ResultDimension = $"{(int)WidthMm} × {(int)HeightMm} mm";
            }
            else
            {
                var d = DiameterMm / 1000.0;
                area = DuctPressureLoss.AreaM2(DuctItemType.Rohr, 0, 0, d);
                dh = d;
                ResultDimension = $"Ø {(int)DiameterMm} mm";
            }
        }

        // Die Rechnung der Strecke steht im Rechenkern (dieselbe wie in der Druckverlust-Tabelle)
        var strecke = DuctPressureLoss.CalcSegment(VdotM3h, area, dh, 0, 0, RoughnessMm, rho, nu_m2s);
        var velocity = strecke.VelocityMps;

        ResultAreaM2 = area;
        ResultDhM = dh;
        ResultVelocityMps = velocity;

        ResultReynolds = strecke.Re;
        ResultDpPerM = strecke.R_PaPerM;

        // Bewertung
        if (velocity <= 0)
            ResultAssessment = "—";
        else if (ResultVMaxRecommended <= 0)
            ResultAssessment = "Kein Richtwert hinterlegt (Daten → Eigene Vorgaben…)";
        else if (velocity <= ResultVMaxRecommended * 0.8)
            ResultAssessment = "Gut — komfortable Reserve";
        else if (velocity <= ResultVMaxRecommended)
            ResultAssessment = "OK — innerhalb des Richtwerts";
        else if (velocity <= ResultVMaxRecommended * 1.2)
            ResultAssessment = "Grenzwertig — leicht über dem Richtwert";
        else
            ResultAssessment = "Zu hoch — deutlich über dem Richtwert";
    }

    private void ClearResults()
    {
        ResultDimension = "—";
        ResultVelocityMps = 0;
        ResultDpPerM = 0;
        ResultReynolds = 0;
        ResultAreaM2 = 0;
        ResultDhM = 0;
        ResultAssessment = "";
    }
}
