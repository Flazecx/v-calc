using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Acoustics;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Ein Bauteil der Schallkette in der Anzeige. Die Zahlen kommen aus dem Rechenkern
/// (<see cref="SoundChain"/>); hier wird nichts gerechnet.
/// </summary>
public partial class SoundStepVm : ObservableObject
{
    public DeviceViewModel Device { get; }

    /// <summary>Ergebnis des Rechenkerns für dieses Bauteil, mit allen Zwischenständen.</summary>
    public SoundChainStep Calc { get; private set; }

    public string Name => Device.BlockLabel;
    public string Typ => Device.TypShort;

    public double LA_In_dBA => Calc.LA_In_dBA;
    public double LA_Out_dBA => Calc.LA_Out_dBA;
    public double[] OctaveIn => Calc.SpecIn;
    public double[] OctaveOut => Calc.SpecOut;

    // Für Detailanzeige (je Schritt)
    public double[] IlApplied => Calc.IlApplied;
    public double[] SrcApplied => Calc.SrcApplied;
    public double[] EigApplied => Calc.EigApplied;

    public SoundStepVm(DeviceViewModel dev, SoundChainStep calc)
    {
        Device = dev;
        Calc = calc;
    }

    /// <summary>
    /// Aktualisiert die berechneten Werte ohne die Zeile neu zu erstellen (In-Place-Update).
    /// Löst PropertyChanged aus, damit SoundRowVm-Abonnenten ihre Texte aktualisieren.
    /// </summary>
    internal void Update(SoundChainStep calc)
    {
        Calc = calc;
        // Alle Properties als geändert melden (SoundRowVm hört darauf)
        OnPropertyChanged(string.Empty);
    }
}
