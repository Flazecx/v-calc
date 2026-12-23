using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Der Raum-Volumenstrom wird auf 10 m³/h aufgerundet. Ein Wert, der rechnerisch genau auf
/// einer Zehnerstufe liegt, muss dort bleiben – auch wenn die Gleitkomma-Rechnung ihn um ein
/// Billionstel darüber ablegt.
/// </summary>
public class RaumLuftmengeRundungTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    [InlineData(0.4, 10)]
    [InlineData(10, 10)]
    [InlineData(10.01, 20)]
    [InlineData(104, 110)]
    [InlineData(110, 110)]
    [InlineData(110.5, 120)]
    [InlineData(2990, 2990)]
    [InlineData(2990.2, 3000)]
    public void RoundUpTo10_RoundsUpToTheNextStep(double eingabe, double erwartet)
    {
        Assert.Equal(erwartet, RoomRowViewModel.RoundUpTo10(eingabe), 9);
    }

    [Theory]
    [InlineData(50, 2.2, 110)]      // 50 · 2.2 = 110.00000000000001
    [InlineData(30, 1.1, 40)]       // 33.000000000000004 → 40 (echtes Aufrunden)
    [InlineData(3, 36.6, 110)]      // 109.80000000000001 → 110
    [InlineData(7, 30, 210)]
    [InlineData(100, 1.1, 110)]     // 110.00000000000001
    public void RoundUpTo10_ProductOnAStep_StaysOnTheStep(double a, double b, double erwartet)
    {
        Assert.Equal(erwartet, RoomRowViewModel.RoundUpTo10(a * b), 9);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RoundUpTo10_NotANumber_GivesZero(double eingabe)
    {
        Assert.Equal(0.0, RoomRowViewModel.RoundUpTo10(eingabe));
    }

    [Fact]
    public void Room_FiftyPersonsAtTwoPointTwo_NeedsExactly110()
    {
        var raum = new RoomRowViewModel
        {
            Name = "Saal", Area_m2 = 100, Persons = 50,
            VdotPerArea_m3h = 0, VdotPerPerson_m3h = 2.2,
        };

        Assert.Equal(110.0, raum.Qv_m3h, 9);
    }
}
