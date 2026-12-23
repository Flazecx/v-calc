using Lueftungstool.Wpf.Helpers;

namespace Lueftungstool.Tests;

public class SoundFormattingTests
{
    [Fact]
    public void FormatDbA_NaN_ReturnsDash()
    {
        Assert.Equal("—", SoundFormatting.FormatDbA(double.NaN));
    }

    [Fact]
    public void FormatDbA_NegativeInfinity_ReturnsDash()
    {
        Assert.Equal("—", SoundFormatting.FormatDbA(double.NegativeInfinity));
    }

    [Fact]
    public void FormatDbA_PositiveInfinity_ReturnsDash()
    {
        Assert.Equal("—", SoundFormatting.FormatDbA(double.PositiveInfinity));
    }

    [Fact]
    public void FormatDbA_ValidValue_ReturnsFormatted()
    {
        var result = SoundFormatting.FormatDbA(42.5);
        Assert.Equal("42.5 dB(A)", result);
    }

    [Fact]
    public void FormatDbA_Zero_ReturnsFormatted()
    {
        var result = SoundFormatting.FormatDbA(0.0);
        Assert.Equal("0.0 dB(A)", result);
    }

    [Fact]
    public void FormatDelta_PositiveValue_ReturnsPlusPrefix()
    {
        var result = SoundFormatting.FormatDelta(3.2);
        Assert.StartsWith("+", result);
        Assert.Contains("3.2", result);
    }

    [Fact]
    public void FormatDelta_NegativeValue_ReturnsNegative()
    {
        var result = SoundFormatting.FormatDelta(-5.0);
        Assert.StartsWith("-", result);
    }

    [Fact]
    public void FormatDelta_NaN_ReturnsDash()
    {
        Assert.Equal("—", SoundFormatting.FormatDelta(double.NaN));
    }

    [Fact]
    public void FormatDelta_NegativeInfinity_ReturnsDash()
    {
        Assert.Equal("—", SoundFormatting.FormatDelta(double.NegativeInfinity));
    }
}
