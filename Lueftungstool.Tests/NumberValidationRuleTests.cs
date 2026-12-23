using System.Globalization;
using Lueftungstool.Wpf.Validation;

namespace Lueftungstool.Tests;

/// <summary>Tests für die deklarative numerische XAML-Validierungsregel.</summary>
public class NumberValidationRuleTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    [Fact]
    public void Empty_Required_IsInvalid()
    {
        var r = new NumberValidationRule { AllowEmpty = false };
        Assert.False(r.Validate("", Inv).IsValid);
    }

    [Fact]
    public void Empty_AllowEmpty_IsValid()
    {
        var r = new NumberValidationRule { AllowEmpty = true };
        Assert.True(r.Validate("   ", Inv).IsValid);
    }

    [Fact]
    public void NonNumeric_IsInvalid()
    {
        var r = new NumberValidationRule();
        Assert.False(r.Validate("abc", Inv).IsValid);
    }

    [Fact]
    public void PlainNumber_IsValid()
    {
        var r = new NumberValidationRule();
        Assert.True(r.Validate("3.5", Inv).IsValid);
    }

    [Theory]
    [InlineData("50", true)]
    [InlineData("0", true)]
    [InlineData("100", true)]
    [InlineData("-1", false)]
    [InlineData("150", false)]
    public void Range_IsRespected(string input, bool expectedValid)
    {
        var r = new NumberValidationRule { Min = 0, Max = 100 };
        Assert.Equal(expectedValid, r.Validate(input, Inv).IsValid);
    }

    [Theory]
    [InlineData("3", true)]
    [InlineData("3.5", false)]
    public void IntegerOnly_RejectsDecimals(string input, bool expectedValid)
    {
        var r = new NumberValidationRule { IntegerOnly = true };
        Assert.Equal(expectedValid, r.Validate(input, Inv).IsValid);
    }

    [Fact]
    public void Comma_IsDecimalSeparator_InGermanCulture()
    {
        // Im de-DE-Kontext ist das Komma das Dezimaltrennzeichen → 3,5 = 3.5.
        var r = new NumberValidationRule { Min = 0, Max = 10 };
        Assert.True(r.Validate("3,5", De).IsValid);
    }
}
