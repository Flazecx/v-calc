using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

public class NutzungsdatenRowViewModelTests
{
    private static string GetValidationError(NutzungsdatenRowViewModel vm, string propertyName)
        => vm[propertyName];

    [Theory]
    [InlineData("50", true)]    // gültig
    [InlineData("-5", false)]   // negativ
    [InlineData("abc", false)]  // keine Zahl
    [InlineData("", true)]      // leer = OK
    [InlineData("0", true)]     // null = OK
    [InlineData("100", true)]   // max = OK
    public void ValidateNonNegativeNumber_VdotProPerson(string input, bool isValid)
    {
        var vm = new NutzungsdatenRowViewModel { VdotProPerson_m3h = input };
        var error = GetValidationError(vm, nameof(NutzungsdatenRowViewModel.VdotProPerson_m3h));
        Assert.Equal(isValid, string.IsNullOrEmpty(error));
    }

    [Theory]
    [InlineData("50", true)]
    [InlineData("-5", false)]   // negativ
    [InlineData("abc", false)]  // keine Zahl
    [InlineData("", true)]      // leer = OK
    public void ValidateNonNegativeNumber_VdotProFlaeche(string input, bool isValid)
    {
        var vm = new NutzungsdatenRowViewModel { VdotProFlaeche_m3hm2 = input };
        var error = GetValidationError(vm, nameof(NutzungsdatenRowViewModel.VdotProFlaeche_m3hm2));
        Assert.Equal(isValid, string.IsNullOrEmpty(error));
    }

    [Theory]
    [InlineData("50", true)]
    [InlineData("101", false)]  // über 100
    [InlineData("-1", false)]   // negativ
    [InlineData("0", true)]     // unterer Grenzwert OK
    [InlineData("100", true)]   // oberer Grenzwert OK
    [InlineData("", true)]      // leer = OK
    [InlineData("abc", false)]  // keine Zahl
    public void ValidateRh_Tests(string input, bool isValid)
    {
        var vm = new NutzungsdatenRowViewModel { RhSoll_pct = input };
        var error = GetValidationError(vm, nameof(NutzungsdatenRowViewModel.RhSoll_pct));
        Assert.Equal(isValid, string.IsNullOrEmpty(error));
    }

    [Fact]
    public void ValidateNonNegativeNumber_CommaDecimalAccepted()
    {
        // Deutsches Dezimalformat mit Komma
        var vm = new NutzungsdatenRowViewModel { VdotProPerson_m3h = "12,5" };
        var error = GetValidationError(vm, nameof(NutzungsdatenRowViewModel.VdotProPerson_m3h));
        Assert.Empty(error);
    }
}
