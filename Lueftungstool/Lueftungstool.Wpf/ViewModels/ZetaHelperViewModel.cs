using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class ZetaFittingRowVm : ObservableObject
{
    [ObservableProperty] private string name = "";
    [ObservableProperty] private double zetaPerPiece;
    [ObservableProperty] private int count;

    public double SubTotal => ZetaPerPiece * Count;

    partial void OnZetaPerPieceChanged(double value) => OnPropertyChanged(nameof(SubTotal));
    partial void OnCountChanged(int value) => OnPropertyChanged(nameof(SubTotal));
}

public partial class ZetaHelperViewModel : ObservableObject
{
    [ObservableProperty] private double totalZeta;

    public ObservableCollection<ZetaFittingRowVm> Fittings { get; } = new();

    public ZetaHelperViewModel()
    {
        foreach (var item in DefaultFittings())
        {
            item.PropertyChanged += (_, _) => RecalcTotal();
            Fittings.Add(item);
        }

        Fittings.CollectionChanged += (_, _) => RecalcTotal();
    }

    private void RecalcTotal()
    {
        TotalZeta = Fittings.Sum(f => f.SubTotal);
    }

    // Startwerte aus dem Rechenkern; für Bogen und T-Stück die eigenen Vorgaben des Anwenders –
    // dieselben Werte, mit denen das Leitungsnetz rechnet.
    private static ZetaFittingRowVm[] DefaultFittings() => Services.EigeneVorgaben.Formstuecke()
        .Select(f => new ZetaFittingRowVm { Name = f.Name, ZetaPerPiece = f.Zeta })
        .ToArray();
}
