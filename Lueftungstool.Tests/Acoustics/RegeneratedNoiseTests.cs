using Lueftungstool.Core.Acoustics;

namespace Lueftungstool.Tests.Acoustics;

public class RegeneratedNoiseTests
{
    [Fact]
    public void EstimateOverallLwA_DoublingVelocity_Adds18dB()
    {
        // Dipolskalierung: 60·log10(2) ≈ 18.06 dB
        var v1 = RegeneratedNoise.EstimateOverallLwA(1.0, 1.0);
        var v2 = RegeneratedNoise.EstimateOverallLwA(2.0, 1.0);
        Assert.Equal(18.06, v2 - v1, 1);
    }

    [Fact]
    public void EstimateOverallLwA_DoublingArea_Adds3dB()
    {
        var s1 = RegeneratedNoise.EstimateOverallLwA(3.0, 1.0);
        var s2 = RegeneratedNoise.EstimateOverallLwA(3.0, 2.0);
        Assert.Equal(3.01, s2 - s1, 1);
    }

    [Fact]
    public void EstimateOverallLwA_NonPositiveVelocity_IsSilent()
    {
        Assert.True(double.IsNegativeInfinity(RegeneratedNoise.EstimateOverallLwA(0, 1)));
        Assert.True(double.IsNegativeInfinity(RegeneratedNoise.EstimateOverallLwA(-1, 1)));
    }

    [Fact]
    public void EstimateOverallLwA_NonPositiveArea_IsSilent()
    {
        Assert.True(double.IsNegativeInfinity(RegeneratedNoise.EstimateOverallLwA(2, 0)));
    }

    [Fact]
    public void EstimateOverallLwA_AtReference_ReturnsRefLevel()
    {
        var lw = RegeneratedNoise.EstimateOverallLwA(1.0, 1.0, refLevel_dBA: 25.0, vRef_mps: 1.0, sRef_m2: 1.0);
        Assert.Equal(25.0, lw, 3);
    }
}
