using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the maintenance-interval suggestion feature:
/// <list type="bullet">
///   <item><see cref="MaintenanceIntervalSuggestionService.SuggestInterval"/></item>
///   <item><see cref="PlantComponentEntry"/> auto-suggestion on <c>Typ</c> changes</item>
///   <item>Manual override via <c>SetManualMaintenanceInterval</c></item>
///   <item>Reset to auto via <c>ResetToSuggestedInterval</c></item>
///   <item><see cref="PlantComponentsViewModel.IntervalSourceLabel"/></item>
/// </list>
/// </summary>
public class MaintenanceIntervalSuggestionTests
{
    // ── MaintenanceIntervalSuggestionService ──────────────────────────────────

    [Fact]
    public void SuggestInterval_Filter_ReturnsHalbjaehrlich()
    {
        Assert.Equal("Halbjährlich",
            MaintenanceIntervalSuggestionService.SuggestInterval(PlantComponentType.Filter));
    }

    [Fact]
    public void SuggestInterval_Befeuchter_ReturnsHalbjaehrlich()
    {
        Assert.Equal("Halbjährlich",
            MaintenanceIntervalSuggestionService.SuggestInterval(PlantComponentType.Befeuchter));
    }

    [Theory]
    [InlineData(PlantComponentType.Ventilator)]
    [InlineData(PlantComponentType.Waermerueckgewinnung)]
    [InlineData(PlantComponentType.Lufterhitzer)]
    [InlineData(PlantComponentType.Luftkuehler)]
    [InlineData(PlantComponentType.Volumenstromregler)]
    [InlineData(PlantComponentType.Frostschutzthermostat)]
    [InlineData(PlantComponentType.Revisionsschalter)]
    [InlineData(PlantComponentType.Regenhut)]
    [InlineData(PlantComponentType.Aussenluftgitter)]
    [InlineData(PlantComponentType.Brandschutzklappe)]
    public void SuggestInterval_AnnualComponents_ReturnsJaehrlich(PlantComponentType typ)
    {
        Assert.Equal("Jährlich",
            MaintenanceIntervalSuggestionService.SuggestInterval(typ));
    }

    [Theory]
    [InlineData(PlantComponentType.Tropfenabscheider)]
    [InlineData(PlantComponentType.Schalldaempfer)]
    [InlineData(PlantComponentType.Regelklappe)]
    [InlineData(PlantComponentType.Luftauslass)]
    [InlineData(PlantComponentType.Druckfuehler)]
    [InlineData(PlantComponentType.Temperaturfuehler)]
    [InlineData(PlantComponentType.Sonstiges)]
    public void SuggestInterval_NonScheduledComponents_ReturnsNull(PlantComponentType typ)
    {
        Assert.Null(MaintenanceIntervalSuggestionService.SuggestInterval(typ));
    }

    // ── PlantComponentEntry – auto suggestion on construction ─────────────────

    [Fact]
    public void Entry_DefaultConstruction_HasSuggestionForDefaultType()
    {
        // Default Typ is Ventilator (enum value 0), which should suggest "Jährlich"
        var entry = new PlantComponentEntry();
        Assert.Equal("Jährlich", entry.SuggestedMaintenanceInterval);
        Assert.Equal("Jährlich", entry.EffectiveMaintenanceInterval);
        Assert.Equal(MaintenanceIntervalSource.Auto, entry.MaintenanceIntervalSource);
    }

    [Fact]
    public void Entry_TypSetToFilter_SuggestionUpdatedToHalbjaehrlich()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Filter };
        Assert.Equal("Halbjährlich", entry.SuggestedMaintenanceInterval);
        Assert.Equal("Halbjährlich", entry.EffectiveMaintenanceInterval);
        Assert.Equal(MaintenanceIntervalSource.Auto, entry.MaintenanceIntervalSource);
    }

    [Fact]
    public void Entry_TypChangedAfterConstruction_SuggestionUpdated()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Ventilator };
        Assert.Equal("Jährlich", entry.SuggestedMaintenanceInterval);

        entry.Typ = PlantComponentType.Filter;

        Assert.Equal("Halbjährlich", entry.SuggestedMaintenanceInterval);
        Assert.Equal("Halbjährlich", entry.EffectiveMaintenanceInterval);
    }

    [Fact]
    public void Entry_TypWithNoSuggestion_SuggestedIntervalIsNull()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Sonstiges };
        Assert.Null(entry.SuggestedMaintenanceInterval);
        Assert.Null(entry.EffectiveMaintenanceInterval);
    }

    // ── PlantComponentEntry – manual override ─────────────────────────────────

    [Fact]
    public void SetManualMaintenanceInterval_SetsSourceToManual()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Filter };
        entry.SetManualMaintenanceInterval("Jährlich");

        Assert.Equal(MaintenanceIntervalSource.Manual, entry.MaintenanceIntervalSource);
    }

    [Fact]
    public void SetManualMaintenanceInterval_EffectiveIntervalEqualsOverride()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Filter };
        entry.SetManualMaintenanceInterval("Jährlich");

        Assert.Equal("Jährlich", entry.EffectiveMaintenanceInterval);
    }

    [Fact]
    public void SetManualMaintenanceInterval_SuggestedIntervalUnchanged()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Filter };
        entry.SetManualMaintenanceInterval("Jährlich");

        // The automatic suggestion must not be silently overwritten
        Assert.Equal("Halbjährlich", entry.SuggestedMaintenanceInterval);
    }

    [Fact]
    public void SetManualMaintenanceInterval_ThenTypChange_EffectiveIntervalUnchanged()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Ventilator };
        entry.SetManualMaintenanceInterval("Monatlich");

        // Changing Typ should update SuggestedMaintenanceInterval but NOT EffectiveMaintenanceInterval
        // because a manual override is active
        entry.Typ = PlantComponentType.Filter;

        Assert.Equal("Halbjährlich", entry.SuggestedMaintenanceInterval);
        Assert.Equal("Monatlich", entry.EffectiveMaintenanceInterval);
        Assert.Equal(MaintenanceIntervalSource.Manual, entry.MaintenanceIntervalSource);
    }

    // ── PlantComponentEntry – reset to auto ───────────────────────────────────

    [Fact]
    public void ResetToSuggestedInterval_SetsSourceToAuto()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Filter };
        entry.SetManualMaintenanceInterval("Jährlich");
        entry.ResetToSuggestedInterval();

        Assert.Equal(MaintenanceIntervalSource.Auto, entry.MaintenanceIntervalSource);
    }

    [Fact]
    public void ResetToSuggestedInterval_EffectiveIntervalRestored()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Filter };
        entry.SetManualMaintenanceInterval("Jährlich");
        entry.ResetToSuggestedInterval();

        Assert.Equal("Halbjährlich", entry.EffectiveMaintenanceInterval);
    }

    [Fact]
    public void ResetToSuggestedInterval_AfterTypChange_UsesCurrentSuggestion()
    {
        var entry = new PlantComponentEntry { Typ = PlantComponentType.Ventilator };
        entry.SetManualMaintenanceInterval("Monatlich");
        entry.Typ = PlantComponentType.Filter;    // suggestion changed to Halbjährlich
        entry.ResetToSuggestedInterval();

        Assert.Equal("Halbjährlich", entry.EffectiveMaintenanceInterval);
    }

    // ── PlantComponentsViewModel – IntervalSourceLabel ────────────────────────

    [Fact]
    public void IntervalSourceLabel_Auto_ReturnsAutomatisch()
    {
        Assert.Equal("Automatisch",
            PlantComponentsViewModel.IntervalSourceLabel(MaintenanceIntervalSource.Auto));
    }

    [Fact]
    public void IntervalSourceLabel_Manual_ReturnsManuell()
    {
        Assert.Equal("Manuell",
            PlantComponentsViewModel.IntervalSourceLabel(MaintenanceIntervalSource.Manual));
    }
}
