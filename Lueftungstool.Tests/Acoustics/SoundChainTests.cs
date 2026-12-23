using Lueftungstool.Core.Acoustics;

namespace Lueftungstool.Tests.Acoustics;

public class SoundChainTests
{
    private static double[] Flat(double v)
    {
        var a = new double[SoundMath.OctaveHz.Length];
        for (int i = 0; i < a.Length; i++) a[i] = v;
        return a;
    }

    [Fact]
    public void ApplyDevice_PureSource_OnSilentInput_EqualsSource()
    {
        var src = Flat(60);
        var outSpec = SoundChain.ApplyDevice(Flat(double.NegativeInfinity), null, src, null, 1);
        for (int i = 0; i < outSpec.Length; i++)
            Assert.Equal(60, outSpec[i], 6);
    }

    [Fact]
    public void ApplyDevice_DamperReducesIncomingLevel()
    {
        var inSpec = Flat(70);
        var il = Flat(10);
        var outSpec = SoundChain.ApplyDevice(inSpec, il, null, null, 1);
        for (int i = 0; i < outSpec.Length; i++)
            Assert.Equal(60, outSpec[i], 6);
    }

    [Fact]
    public void ApplyDevice_EigenAddedAfterDamping_LimitsSilencerEffect()
    {
        // Starke Dämpfung (40 dB) drückt 70 dB auf 30 dB, aber das Eigengeräusch (45 dB)
        // setzt den Boden: das Ergebnis darf nicht unter ~45 dB fallen.
        var inSpec = Flat(70);
        var il = Flat(40);
        var eigen = Flat(45);
        var outSpec = SoundChain.ApplyDevice(inSpec, il, null, eigen, 1);
        for (int i = 0; i < outSpec.Length; i++)
        {
            Assert.True(outSpec[i] >= 45, $"Band {i} unter Eigengeräusch-Boden");
            Assert.True(outSpec[i] < 45.5, $"Band {i} unerwartet hoch");
        }
    }

    [Fact]
    public void ApplyDevice_EigenWithoutDamper_AddsEnergetically()
    {
        // 60 dB Eingang + 60 dB Eigengeräusch = 63 dB
        var outSpec = SoundChain.ApplyDevice(Flat(60), null, null, Flat(60), 1);
        for (int i = 0; i < outSpec.Length; i++)
            Assert.Equal(63.01, outSpec[i], 1);
    }

    [Fact]
    public void ApplyDevice_CountAppliesToSourceAndEigen()
    {
        // 4 gleiche Quellen: +10·log10(4) ≈ +6.02 dB
        var single = SoundChain.ApplyDevice(Flat(double.NegativeInfinity), null, Flat(50), null, 1);
        var quad = SoundChain.ApplyDevice(Flat(double.NegativeInfinity), null, Flat(50), null, 4);
        Assert.Equal(6.02, quad[0] - single[0], 1);

        var eigSingle = SoundChain.ApplyDevice(Flat(double.NegativeInfinity), null, null, Flat(50), 1);
        var eigQuad = SoundChain.ApplyDevice(Flat(double.NegativeInfinity), null, null, Flat(50), 4);
        Assert.Equal(6.02, eigQuad[0] - eigSingle[0], 1);
    }

    [Fact]
    public void ApplyDevice_DoesNotMutateInput()
    {
        var inSpec = Flat(70);
        SoundChain.ApplyDevice(inSpec, Flat(10), Flat(60), Flat(50), 2);
        Assert.All(inSpec, v => Assert.Equal(70, v, 6));
    }
}
