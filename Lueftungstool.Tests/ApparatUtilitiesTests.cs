using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Utilities;

namespace Lueftungstool.Tests;

/// <summary>
/// Übernahme gespeicherter Apparate-Parameter älterer Stände
/// (<see cref="ApparatUtilities.MigrateLegacyParams"/>).
/// </summary>
public class ApparatUtilitiesTests
{
    [Theory]
    [InlineData("2257")]
    [InlineData("2257.0")]
    [InlineData("2257,0")]
    [InlineData(" 2257 ")]
    public void MigrateLegacyParams_Befeuchter_OldDefault_IsReplacedBySteamEnthalpy(string stored)
    {
        var dict = new Dictionary<string, string> { ["dx_gPerKg"] = "2.0", ["hvap_kJkg"] = stored };

        var changed = ApparatUtilities.MigrateLegacyParams(ApparatTyp.Befeuchter, dict);

        Assert.True(changed);
        Assert.Equal("2676", dict["hvap_kJkg"]);
        Assert.Equal("2.0", dict["dx_gPerKg"]);
    }

    [Theory]
    [InlineData("2676")]
    [InlineData("2500")]
    [InlineData("2700")]
    [InlineData("")]
    [InlineData("abc")]
    public void MigrateLegacyParams_Befeuchter_OtherValues_AreKept(string stored)
    {
        var dict = new Dictionary<string, string> { ["hvap_kJkg"] = stored };

        var changed = ApparatUtilities.MigrateLegacyParams(ApparatTyp.Befeuchter, dict);

        Assert.False(changed);
        Assert.Equal(stored, dict["hvap_kJkg"]);
    }

    [Fact]
    public void MigrateLegacyParams_IsIdempotent()
    {
        var dict = new Dictionary<string, string> { ["hvap_kJkg"] = "2257" };

        Assert.True(ApparatUtilities.MigrateLegacyParams(ApparatTyp.Befeuchter, dict));
        Assert.False(ApparatUtilities.MigrateLegacyParams(ApparatTyp.Befeuchter, dict));
        Assert.Equal("2676", dict["hvap_kJkg"]);
    }

    [Fact]
    public void MigrateLegacyParams_OtherDeviceTypesAndMissingKey_AreUntouched()
    {
        var heater = new Dictionary<string, string> { ["hvap_kJkg"] = "2257" };
        var humidifierWithoutKey = new Dictionary<string, string> { ["rh_target_pct"] = "90" };

        Assert.False(ApparatUtilities.MigrateLegacyParams(ApparatTyp.Lufterhitzer, heater));
        Assert.False(ApparatUtilities.MigrateLegacyParams(ApparatTyp.Befeuchter, humidifierWithoutKey));
        Assert.False(ApparatUtilities.MigrateLegacyParams(ApparatTyp.Befeuchter, null));

        Assert.Equal("2257", heater["hvap_kJkg"]);
        Assert.Single(humidifierWithoutKey);
    }
}
