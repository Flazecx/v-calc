using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

public class InbetriebnahmeViewModelTests
{
    // ── InbetriebnahmeMesspunkt ───────────────────────────────────────────

    [Fact]
    public void BerechneAbweichung_ValidValues_ReturnsCorrectDelta()
    {
        var mp = new InbetriebnahmeMesspunkt { SollWert = "1000", IstWert = "950" };
        Assert.Equal(-50.0, mp.BerechneAbweichung());
    }

    [Fact]
    public void BerechneAbweichung_EmptyIst_ReturnsNull()
    {
        var mp = new InbetriebnahmeMesspunkt { SollWert = "1000", IstWert = "" };
        Assert.Null(mp.BerechneAbweichung());
    }

    [Fact]
    public void BerechneAbweichungProzent_ValidValues_ReturnsPercentage()
    {
        var mp = new InbetriebnahmeMesspunkt { SollWert = "1000", IstWert = "900" };
        Assert.Equal(-10.0, mp.BerechneAbweichungProzent());
    }

    [Fact]
    public void BerechneAbweichungProzent_SollZero_ReturnsNull()
    {
        var mp = new InbetriebnahmeMesspunkt { SollWert = "0", IstWert = "100" };
        Assert.Null(mp.BerechneAbweichungProzent());
    }

    [Fact]
    public void AbweichungText_InOrdnung_ReturnsOkText()
    {
        var mp = new InbetriebnahmeMesspunkt { Status = MesspunktStatus.InOrdnung };
        Assert.Contains("OK", mp.AbweichungText);
    }

    [Fact]
    public void AbweichungText_Mangel_ReturnsMangelText()
    {
        var mp = new InbetriebnahmeMesspunkt { Status = MesspunktStatus.Mangel };
        Assert.Contains("Mangel", mp.AbweichungText);
    }

    [Fact]
    public void AbweichungText_Abweichung_ReturnsAbweichungText()
    {
        var mp = new InbetriebnahmeMesspunkt { Status = MesspunktStatus.Abweichung };
        Assert.Contains("Abweichung", mp.AbweichungText);
    }

    [Fact]
    public void BerechneAbweichungProzent_NegativerSollwert_BehaeltDasVorzeichenDerAbweichung()
    {
        // Unterdruck: Soll −20 Pa, gemessen −25 Pa → 5 Pa tiefer = −25 %, nicht «+25 %»
        var mp = new InbetriebnahmeMesspunkt { SollWert = "-20", IstWert = "-25", Einheit = "Pa" };
        Assert.Equal(-25.0, mp.BerechneAbweichungProzent()!.Value, 9);
    }

    [Fact]
    public void BerechneAbweichung_LiestDezimalkommaUndTausenderzeichen()
    {
        var mp = new InbetriebnahmeMesspunkt { SollWert = "1'000", IstWert = "950,5" };
        Assert.Equal(-49.5, mp.BerechneAbweichung()!.Value, 9);
    }

    [Fact]
    public void AbweichungAlsText_Volumenstrom_InProzent()
    {
        var mp = new InbetriebnahmeMesspunkt { SollWert = "1000", IstWert = "900", Einheit = "m³/h" };
        Assert.Equal("-10 %", mp.AbweichungAlsText(mp.IstWert));
    }

    [Theory]
    [InlineData("°C", "20", "21", "+1 K")]            // 21 statt 20 °C sind 1 K, nicht «5 %»
    [InlineData("% r.F.", "45", "40", "-5 %-Punkte")]
    [InlineData("dB(A)", "35", "38", "+3 dB(A)")]
    public void AbweichungAlsText_EinheitOhneVerhaeltnis_AlsDifferenz(string einheit, string soll, string ist, string erwartet)
    {
        var mp = new InbetriebnahmeMesspunkt { SollWert = soll, IstWert = ist, Einheit = einheit };

        Assert.True(mp.EinheitOhneVerhaeltnis);
        Assert.Equal(erwartet, mp.AbweichungAlsText(mp.IstWert));
    }

    [Fact]
    public void AbweichungAlsText_OhneLesbareWerte_Leer()
    {
        var mp = new InbetriebnahmeMesspunkt { SollWert = "1000", IstWert = "" };
        Assert.Equal(string.Empty, mp.AbweichungAlsText(mp.IstWert));
        Assert.Null(mp.BerechneAbweichungEinreguliert());
    }

    [Fact]
    public void Protokoll_NenntAuchDenEinreguliertenWertMitAbweichung()
    {
        var vm = new InbetriebnahmeViewModel
        {
            ProjectInfo = new AnlagenInfoViewModel { ProjektName = "Testprojekt" }
        };
        vm.Messpunkte.Add(new InbetriebnahmeMesspunkt
        {
            Nr = 1, Bezeichnung = "Zuluft Büro", Einheit = "m³/h",
            SollWert = "1000", IstWert = "800", EinreguliertWert = "980",
            Status = MesspunktStatus.Abweichung,
        });

        vm.GenerateProtokollCommand.Execute(null);

        Assert.Contains("Ist: 800 m³/h (-20 %)", vm.GeneratedProtokoll);
        Assert.Contains("Einreguliert: 980 m³/h (-2 %)", vm.GeneratedProtokoll);
    }

    // ── InbetriebnahmeViewModel ───────────────────────────────────────────

    [Fact]
    public void AddMesspunkt_AddsToCollection()
    {
        var vm = new InbetriebnahmeViewModel();
        vm.AddMesspunktCommand.Execute(null);
        Assert.Single(vm.Messpunkte);
    }

    [Fact]
    public void AddMesspunkt_AssignsIncrementingNr()
    {
        var vm = new InbetriebnahmeViewModel();
        vm.AddMesspunktCommand.Execute(null);
        vm.AddMesspunktCommand.Execute(null);
        Assert.Equal(1, vm.Messpunkte[0].Nr);
        Assert.Equal(2, vm.Messpunkte[1].Nr);
    }

    [Fact]
    public void RemoveMesspunkt_RemovesSelected()
    {
        var vm = new InbetriebnahmeViewModel();
        vm.AddMesspunktCommand.Execute(null);
        vm.SelectedMesspunkt = vm.Messpunkte[0];
        vm.RemoveMesspunktCommand.Execute(null);
        Assert.Empty(vm.Messpunkte);
    }

    [Fact]
    public void CanGenerate_WithoutProjektName_ReturnsFalse()
    {
        var vm = new InbetriebnahmeViewModel();
        vm.AddMesspunktCommand.Execute(null);
        // ProjectInfo not set → ProjektName is null → CanGenerate is false
        Assert.False(vm.CanGenerate);
    }

    [Fact]
    public void CanGenerate_WithProjektNameAndMesspunkt_ReturnsTrue()
    {
        var vm = new InbetriebnahmeViewModel();
        vm.ProjectInfo = new AnlagenInfoViewModel { ProjektName = "Testprojekt" };
        vm.AddMesspunktCommand.Execute(null);
        Assert.True(vm.CanGenerate);
    }

    [Fact]
    public void GenerateProtokoll_ContainsProjektName()
    {
        var vm = new InbetriebnahmeViewModel
        {
            ProjectInfo = new AnlagenInfoViewModel { ProjektName = "Testprojekt XY" }
        };
        vm.AddMesspunktCommand.Execute(null);
        vm.GenerateProtokollCommand.Execute(null);
        Assert.Contains("Testprojekt XY", vm.GeneratedProtokoll);
    }

    [Fact]
    public void GenerateProtokoll_ContainsSummary()
    {
        var vm = new InbetriebnahmeViewModel
        {
            ProjectInfo = new AnlagenInfoViewModel { ProjektName = "Testprojekt" }
        };
        vm.AddMesspunktCommand.Execute(null);
        vm.Messpunkte[0].Status = MesspunktStatus.InOrdnung;
        vm.GenerateProtokollCommand.Execute(null);
        Assert.Contains("In Ordnung", vm.GeneratedProtokoll);
    }

    [Fact]
    public void GenerateProtokoll_WithAbweichung_ListsInSection()
    {
        var vm = new InbetriebnahmeViewModel { ProjectInfo = new AnlagenInfoViewModel { ProjektName = "Test" } };
        vm.AddMesspunktCommand.Execute(null);
        vm.Messpunkte[0].Status = MesspunktStatus.Abweichung;
        vm.Messpunkte[0].Bezeichnung = "Zuluft EG";
        vm.GenerateProtokollCommand.Execute(null);
        Assert.Contains("Zuluft EG", vm.GeneratedProtokoll);
        Assert.Contains("ABWEICHUNGEN", vm.GeneratedProtokoll);
    }

    [Fact]
    public void ResetForm_ClearsAll()
    {
        var vm = new InbetriebnahmeViewModel { ProjectInfo = new AnlagenInfoViewModel { ProjektName = "Test" } };
        vm.AddMesspunktCommand.Execute(null);
        vm.GenerateProtokollCommand.Execute(null);
        vm.ResetFormCommand.Execute(null);
        Assert.Empty(vm.Messpunkte);
        Assert.Equal(string.Empty, vm.GeneratedProtokoll);
    }

    [Fact]
    public void AnzahlInOrdnung_CountsCorrectly()
    {
        var vm = new InbetriebnahmeViewModel();
        vm.AddMesspunktCommand.Execute(null);
        vm.AddMesspunktCommand.Execute(null);
        vm.Messpunkte[0].Status = MesspunktStatus.InOrdnung;
        vm.Messpunkte[1].Status = MesspunktStatus.Mangel;
        Assert.Equal(1, vm.AnzahlInOrdnung);
        Assert.Equal(1, vm.AnzahlMaengel);
        Assert.Equal(0, vm.AnzahlAbweichungen);
    }

    // ── PlantComponentRegistry integration ────────────────────────────────────

    [Fact]
    public void PlantComponentRegistry_DefaultIsNull()
    {
        var vm = new InbetriebnahmeViewModel();
        Assert.Null(vm.PlantComponentRegistry);
    }

    [Fact]
    public void PlantComponentRegistry_WhenSet_EnablesCanSuggestFromRegistry()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = new System.Collections.ObjectModel.ObservableCollection<PlantComponentEntry>
        {
            new()
            {
                Name                      = "Zuluftventilator",
                Typ                       = PlantComponentType.Ventilator,
                RelevantForInbetriebnahme = true,
            }
        };
        vm.PlantComponentRegistry = registry;
        Assert.True(vm.CanSuggestFromRegistry);
    }

    [Fact]
    public void SuggestMesspunkteFromRegistry_AssignsSequentialNr()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = new System.Collections.ObjectModel.ObservableCollection<PlantComponentEntry>
        {
            new() { Name = "Gerät 1", Typ = PlantComponentType.Ventilator,   RelevantForInbetriebnahme = true },
            new() { Name = "Gerät 2", Typ = PlantComponentType.Lufterhitzer, RelevantForInbetriebnahme = true },
        };
        vm.PlantComponentRegistry = registry;
        vm.SuggestMesspunkteFromRegistryCommand.Execute(null);

        Assert.Equal(2, vm.Messpunkte.Count);
        Assert.Equal(1, vm.Messpunkte[0].Nr);
        Assert.Equal(2, vm.Messpunkte[1].Nr);
    }

    [Fact]
    public void SuggestMesspunkteFromRegistry_FiltersOutNonIbnEntries()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = new System.Collections.ObjectModel.ObservableCollection<PlantComponentEntry>
        {
            new() { Name = "Ventilator",    Typ = PlantComponentType.Ventilator,     RelevantForInbetriebnahme = true  },
            new() { Name = "Regenhut",      Typ = PlantComponentType.Regenhut,       RelevantForInbetriebnahme = false },
        };
        vm.PlantComponentRegistry = registry;
        vm.SuggestMesspunkteFromRegistryCommand.Execute(null);

        Assert.Single(vm.Messpunkte);
        Assert.Equal("Ventilator", vm.Messpunkte[0].Bezeichnung);
    }
}
