using Lueftungstool.Core.Acoustics;

namespace Lueftungstool.Tests.Acoustics;

public class RoomAcousticsTests
{
    // ── Endreflexion (Mündungsreflexion) ─────────────────────────────────

    [Fact]
    public void EndReflectionLoss_ReturnsEightPositiveBands()
    {
        var il = RoomAcoustics.EndReflectionLoss(0.2);
        Assert.Equal(SoundMath.OctaveHz.Length, il.Length);
        Assert.All(il, v => Assert.True(v >= 0));
    }

    [Fact]
    public void EndReflectionLoss_IsLargerAtLowFrequencies()
    {
        var il = RoomAcoustics.EndReflectionLoss(0.2);
        // 63 Hz wird stark gedämpft, 8000 Hz kaum.
        Assert.True(il[0] > il[7]);
        // streng monoton fallend
        for (int i = 1; i < il.Length; i++)
            Assert.True(il[i] < il[i - 1]);
    }

    [Fact]
    public void EndReflectionLoss_SmallerDiameterDampsMore()
    {
        var small = RoomAcoustics.EndReflectionLoss(0.1);
        var large = RoomAcoustics.EndReflectionLoss(0.4);
        for (int i = 0; i < small.Length; i++)
            Assert.True(small[i] > large[i]);
    }

    [Fact]
    public void EndReflectionLoss_KnownValue_63Hz_200mm()
    {
        // ΔL = 10·log10(1 + (c/(π·f·D))²), c=343, f=63, D=0.2 → ≈ 18.81 dB
        var il = RoomAcoustics.EndReflectionLoss(0.2);
        Assert.Equal(18.81, il[0], 1);
    }

    [Fact]
    public void EndReflectionLoss_NonPositiveDiameter_UsesDefault()
    {
        var fallback = RoomAcoustics.EndReflectionLoss(0);
        var explicitDefault = RoomAcoustics.EndReflectionLoss(0.2);
        Assert.Equal(explicitDefault, fallback);
    }

    [Fact]
    public void EndReflectionLoss_OpeningInWallOrCeiling_ReflectsLessThanAFreeOpening()
    {
        // Bündig in Wand oder Decke strahlt die Öffnung in den Halbraum und ist besser an den
        // Raum angekoppelt: bei tiefen Frequenzen 3 dB weniger Reflexion als frei im Raum.
        var frei = RoomAcoustics.EndReflectionLoss(0.2, 1);
        var wand = RoomAcoustics.EndReflectionLoss(0.2, 2);

        for (int i = 0; i < frei.Length; i++)
            Assert.True(wand[i] < frei[i]);
        Assert.Equal(3.0, frei[0] - wand[0], 1);           // 63 Hz: fast die vollen 3 dB
        Assert.True(frei[7] - wand[7] < 0.05);             // 8 kHz: praktisch kein Unterschied
    }

    [Fact]
    public void EndReflectionLoss_KnownValue_63Hz_200mm_InWall()
    {
        // ΔL = 10·log10(1 + (c/(π·f·D))²/Q), c=343, f=63, D=0.2, Q=2
        // (343/(π·63·0.2))² = 75.08; /2 = 37.54; 10·log10(38.54) = 15.86 dB
        var il = RoomAcoustics.EndReflectionLoss(0.2, 2);
        Assert.Equal(15.86, il[0], 2);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-3)]
    public void EndReflectionLoss_FreeOpening_IsTheDefault(double q)
    {
        Assert.Equal(RoomAcoustics.EndReflectionLoss(0.2), RoomAcoustics.EndReflectionLoss(0.2, q));
    }

    [Fact]
    public void EndReflectionLoss_SmallerSolidAngle_ReflectsLess()
    {
        var q1 = RoomAcoustics.EndReflectionLoss(0.16, 1)[1];
        var q2 = RoomAcoustics.EndReflectionLoss(0.16, 2)[1];
        var q4 = RoomAcoustics.EndReflectionLoss(0.16, 4)[1];
        var q8 = RoomAcoustics.EndReflectionLoss(0.16, 8)[1];

        Assert.True(q1 > q2 && q2 > q4 && q4 > q8);
    }

    // ── Absorptionsfläche aus Volumen ────────────────────────────────────

    [Fact]
    public void AbsorptionFromVolume_KnownValue()
    {
        // S ≈ 6·V^(2/3) = 6·60^(2/3) ≈ 91.96 m²; A = 0.15·S ≈ 13.79 m²
        var a = RoomAcoustics.AbsorptionFromVolume(60, 0.15);
        Assert.Equal(13.79, a, 1);
    }

    [Fact]
    public void AbsorptionFromVolume_IncreasesWithVolume()
    {
        var small = RoomAcoustics.AbsorptionFromVolume(30, 0.15);
        var large = RoomAcoustics.AbsorptionFromVolume(300, 0.15);
        Assert.True(large > small);
    }

    [Fact]
    public void AbsorptionFromVolume_NonPositiveVolume_ReturnsOne()
    {
        Assert.Equal(1.0, RoomAcoustics.AbsorptionFromVolume(0, 0.15));
        Assert.Equal(1.0, RoomAcoustics.AbsorptionFromVolume(-5, 0.15));
    }

    // ── Lw → Lp im Raum ──────────────────────────────────────────────────

    [Fact]
    public void SoundPressureFromPower_KnownValue_1kHz()
    {
        // Lw=80, n=1, D=0.3, r=2, Q=2, A=20
        //   Mündungsreflexion: (343/(π·1000·0.3))² = 0.1325; /Q = 0.0662; 10·log10(1.0662) = 0.28 dB
        //   Raum: 10·log10(2/(4π·2²) + 4/20) = 10·log10(0.2398) = −6.20 dB
        //   Lp = 80 − 0.28 − 6.20 = 73.52 dB
        var lw = MakeFlat(double.NegativeInfinity);
        lw[4] = 80; // 1000 Hz
        var lp = RoomAcoustics.SoundPressureFromPower(lw, 1, 0.3, 2, 2, 20);
        Assert.Equal(73.52, lp[4], 2);
    }

    [Fact]
    public void SoundPressureFromPower_LpIsBelowLw()
    {
        var lw = MakeFlat(75);
        var lp = RoomAcoustics.SoundPressureFromPower(lw, 1, 0.3, 2, 2, 20);
        for (int i = 0; i < lp.Length; i++)
            Assert.True(lp[i] < lw[i]);
    }

    [Fact]
    public void SoundPressureFromPower_MoreAbsorption_LowersLevel()
    {
        var lw = MakeFlat(75);
        var dry = RoomAcoustics.SoundPressureFromPower(lw, 1, 0.3, 2, 2, 50);
        var live = RoomAcoustics.SoundPressureFromPower(lw, 1, 0.3, 2, 2, 10);
        Assert.True(dry[4] < live[4]);
    }

    [Fact]
    public void SoundPressureFromPower_HigherDirectivity_RaisesLevel()
    {
        var lw = MakeFlat(75);
        var free = RoomAcoustics.SoundPressureFromPower(lw, 1, 0.3, 1, 1, 20);
        var corner = RoomAcoustics.SoundPressureFromPower(lw, 1, 0.3, 1, 8, 20);
        Assert.True(corner[4] > free[4]);
    }

    [Fact]
    public void SoundPressureFromPower_NoPowerBand_StaysSilent()
    {
        var lw = MakeFlat(double.NegativeInfinity);
        var lp = RoomAcoustics.SoundPressureFromPower(lw, 1, 0.3, 2, 2, 20);
        Assert.All(lp, v => Assert.True(double.IsNegativeInfinity(v)));
    }

    [Fact]
    public void SoundPressureFromPower_DiffuseFieldIndependentOfOutletSplit()
    {
        // Bei vernachlässigbarem Direktfeld (großer Abstand) ist das Diffusfeld
        // unabhängig davon, ob die Leistung auf 1 oder n Auslässe aufgeteilt wird —
        // sofern der Auslassdurchmesser (Endreflexion) gleich bleibt.
        var lw = MakeFlat(75);
        var one = RoomAcoustics.SoundPressureFromPower(lw, 1, 0.3, 50, 2, 20);
        var many = RoomAcoustics.SoundPressureFromPower(lw, 4, 0.3, 50, 2, 20);
        Assert.Equal(one[4], many[4], 1);
    }

    private static double[] MakeFlat(double value)
    {
        var arr = new double[SoundMath.OctaveHz.Length];
        for (int i = 0; i < arr.Length; i++) arr[i] = value;
        return arr;
    }
}
