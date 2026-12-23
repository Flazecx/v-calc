using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the two control-concept suggestion services and the new commands
/// in <see cref="MaintenanceDocumentViewModel"/> and <see cref="InbetriebnahmeViewModel"/>.
/// </summary>
public class ControlConceptSuggestionsTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static ControlConceptDefinition FullConcept() => new()
    {
        Functions = new FunctionConfig
        {
            ZuluftventilatorEnabled  = true,
            AbluftventilatorEnabled  = true,
            WrgEnabled               = true,
            HeizregisterEnabled      = true,
            KuehlregisterEnabled     = true,
            BefeuchterEnabled        = true,
            DruckregelungEnabled     = true,
            Co2RegelungEnabled       = true,
        },
        Safety = new SafetyConfig
        {
            FrostschutzEnabled      = true,
            BrandfallEnabled        = true,
            FilteralarmEnabled      = true,
        },
        OperatingMode = new OperatingModeConfig
        {
            Komfort   = true,
            Reduziert = true,
            Nacht     = true,
            Brandfall = true,
        },
    };

    private static ControlConceptDefinition FanOnlyConcept() => new()
    {
        Functions = new FunctionConfig
        {
            ZuluftventilatorEnabled = true,
            AbluftventilatorEnabled = false,
        },
        Safety = new SafetyConfig
        {
            FrostschutzEnabled  = false,
            BrandfallEnabled    = false,
            FilteralarmEnabled  = false,
        },
    };

    // ── ControlConceptToMaintenanceSuggestions ────────────────────────────────

    [Fact]
    public void MaintenanceSuggestions_EmptyConcept_ReturnsEmptySet()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = false,
                AbluftventilatorEnabled = false,
            },
            Safety = new SafetyConfig
            {
                FrostschutzEnabled = false,
                BrandfallEnabled   = false,
                FilteralarmEnabled = false,
            },
        };
        var result = ControlConceptToMaintenanceSuggestions.SuggestDeviceNames(concept);
        Assert.Empty(result);
    }

    [Fact]
    public void MaintenanceSuggestions_FanOnly_ReturnsFanName()
    {
        var result = ControlConceptToMaintenanceSuggestions.SuggestDeviceNames(FanOnlyConcept());
        Assert.Contains("Zuluftventilator", result);
        Assert.DoesNotContain("Abluftventilator", result);
    }

    [Fact]
    public void MaintenanceSuggestions_WithWrg_IncludesWrg()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { WrgEnabled = true },
        };
        var result = ControlConceptToMaintenanceSuggestions.SuggestDeviceNames(concept);
        Assert.Contains("Wärmerückgewinnung", result);
    }

    [Fact]
    public void MaintenanceSuggestions_WithFilterAlarm_IncludesFilters()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { FilteralarmEnabled = true },
        };
        var result = ControlConceptToMaintenanceSuggestions.SuggestDeviceNames(concept);
        Assert.Contains("Zuluftfilter", result);
        Assert.Contains("Abluftfilter", result);
    }

    [Fact]
    public void MaintenanceSuggestions_WithBefeuchter_IncludesBefeuchterAndTropfenabscheider()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { BefeuchterEnabled = true },
        };
        var result = ControlConceptToMaintenanceSuggestions.SuggestDeviceNames(concept);
        Assert.Contains("Befeuchter", result);
        Assert.Contains("Tropfenabscheider", result);
    }

    [Fact]
    public void MaintenanceSuggestions_WithBrandfall_IncludesBrandschutzklappe()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { BrandfallEnabled = true },
        };
        var result = ControlConceptToMaintenanceSuggestions.SuggestDeviceNames(concept);
        Assert.Contains("Brandschutzklappe", result);
    }

    [Fact]
    public void MaintenanceSuggestions_FullConcept_ContainsAllMajorDevices()
    {
        var result = ControlConceptToMaintenanceSuggestions.SuggestDeviceNames(FullConcept());

        Assert.Contains("Zuluftventilator",    result);
        Assert.Contains("Abluftventilator",    result);
        Assert.Contains("Zuluftfilter",        result);
        Assert.Contains("Abluftfilter",        result);
        Assert.Contains("Wärmerückgewinnung",  result);
        Assert.Contains("Lufterhitzer",        result);
        Assert.Contains("Luftkühler",          result);
        Assert.Contains("Befeuchter",          result);
        Assert.Contains("Tropfenabscheider",   result);
        Assert.Contains("Brandschutzklappe",   result);
    }

    // ── ControlConceptToCommissioningSuggestions ──────────────────────────────

    [Fact]
    public void CommissioningSuggestions_EmptyConcept_ReturnsEmptyList()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = false,
                AbluftventilatorEnabled = false,
            },
            Safety = new SafetyConfig
            {
                FrostschutzEnabled = false,
                BrandfallEnabled   = false,
                FilteralarmEnabled = false,
            },
            OperatingMode = new OperatingModeConfig
            {
                Komfort   = false,
                Reduziert = false,
                Nacht     = false,
                Brandfall = false,
            },
        };
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(concept);
        Assert.Empty(result);
    }

    [Fact]
    public void CommissioningSuggestions_FanOnly_ContainsFanMeasurementPoints()
    {
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(FanOnlyConcept());
        Assert.Contains(result, mp => mp.Bezeichnung == "Zuluftvolumenstrom");
        Assert.DoesNotContain(result, mp => mp.Bezeichnung == "Abluftvolumenstrom");
    }

    [Fact]
    public void CommissioningSuggestions_SequentialNr_StartsAtOne()
    {
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(FanOnlyConcept());
        Assert.True(result.Count > 0);
        Assert.Equal(1, result[0].Nr);
    }

    [Fact]
    public void CommissioningSuggestions_NrIsConsecutive()
    {
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(FullConcept());
        for (int i = 0; i < result.Count; i++)
            Assert.Equal(i + 1, result[i].Nr);
    }

    [Fact]
    public void CommissioningSuggestions_HeatingCoil_HasSollWertFromSetpoints()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { HeizregisterEnabled = true },
            Setpoints = new SetpointConfig { SollZulufttemperaturHeizen = 22.5 },
        };
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(concept);
        var mp = Assert.Single(result, m => m.Bezeichnung == "Zulufttemperatur Heizen");
        Assert.Equal("22.5", mp.SollWert);
    }

    [Fact]
    public void CommissioningSuggestions_CoolingCoil_HasSollWertFromSetpoints()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { KuehlregisterEnabled = true },
            Setpoints = new SetpointConfig { SollZulufttemperaturKuehlen = 16.0 },
        };
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(concept);
        var mp = Assert.Single(result, m => m.Bezeichnung == "Zulufttemperatur Kühlen");
        Assert.Equal("16.0", mp.SollWert);
    }

    [Fact]
    public void CommissioningSuggestions_PressureControl_LeavesTheSetpointToCommissioning()
    {
        // Der Sollwert einer Druckregelung hängt vom Ort des Fühlers ab: Das Programm gibt
        // keinen vor, der Messpunkt steht mit leerem Soll im Protokoll.
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { DruckregelungEnabled = true },
        };
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(concept);
        var mp = Assert.Single(result, m => m.Bezeichnung == "Kanaldruck Sollwert");
        Assert.Equal("Pa", mp.Einheit);
        Assert.Equal("", mp.SollWert);
    }

    [Fact]
    public void CommissioningSuggestions_WithFrostschutz_IncludesFrostInterlock()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { FrostschutzEnabled = true },
        };
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(concept);
        Assert.Contains(result, mp => mp.Bezeichnung == "Frostschutzverriegelung");
    }

    [Fact]
    public void CommissioningSuggestions_WithBrandfall_IncludesBrandfallInterlock()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { BrandfallEnabled = true },
            OperatingMode = new OperatingModeConfig { Brandfall = true },
        };
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(concept);
        Assert.Contains(result, mp => mp.Bezeichnung == "Brandfallsteuerung Verriegelung");
    }

    [Fact]
    public void CommissioningSuggestions_WithOperatingModes_IncludesModeSteps()
    {
        var concept = new ControlConceptDefinition
        {
            OperatingMode = new OperatingModeConfig
            {
                Komfort   = true,
                Reduziert = true,
                Nacht     = true,
            },
        };
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(concept);
        Assert.Contains(result, mp => mp.Bezeichnung == "Betriebsart Komfort – Funktion");
        Assert.Contains(result, mp => mp.Bezeichnung == "Betriebsart Reduziert – Funktion");
        Assert.Contains(result, mp => mp.Bezeichnung == "Betriebsart Nacht – Funktion");
    }

    [Fact]
    public void CommissioningSuggestions_FullConcept_AllPointsPresent()
    {
        var result = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(FullConcept());

        Assert.Contains(result, mp => mp.Bezeichnung == "Zuluftvolumenstrom");
        Assert.Contains(result, mp => mp.Bezeichnung == "Abluftvolumenstrom");
        Assert.Contains(result, mp => mp.Bezeichnung == "WRG Wirkungsgrad");
        Assert.Contains(result, mp => mp.Bezeichnung == "Zulufttemperatur Heizen");
        Assert.Contains(result, mp => mp.Bezeichnung == "Zulufttemperatur Kühlen");
        Assert.Contains(result, mp => mp.Bezeichnung == "Zuluftfeuchte");
        Assert.Contains(result, mp => mp.Bezeichnung == "Kanaldruck Sollwert");
        Assert.Contains(result, mp => mp.Bezeichnung == "CO₂-Grenzwert Warnung");
        Assert.Contains(result, mp => mp.Bezeichnung == "Frostschutzverriegelung");
        Assert.Contains(result, mp => mp.Bezeichnung == "Filterdruckwächter Alarm");
        Assert.Contains(result, mp => mp.Bezeichnung == "Brandfallsteuerung Verriegelung");
        Assert.Contains(result, mp => mp.Bezeichnung == "Betriebsart Komfort – Funktion");
        Assert.Contains(result, mp => mp.Bezeichnung == "Betriebsart Reduziert – Funktion");
        Assert.Contains(result, mp => mp.Bezeichnung == "Betriebsart Nacht – Funktion");
        Assert.Contains(result, mp => mp.Bezeichnung == "Betriebsart Brandfall – Funktion");
    }

    // ── MaintenanceDocumentViewModel.SuggestDevicesFromControlConceptCommand ──

    [Fact]
    public void MaintenanceVm_SuggestCommand_CannotExecute_WhenControlConceptIsNull()
    {
        var vm = new MaintenanceDocumentViewModel();
        // ControlConcept is null by default
        Assert.False(vm.SuggestDevicesFromControlConceptCommand.CanExecute(null));
    }

    [Fact]
    public void MaintenanceVm_SuggestCommand_CanExecute_WhenControlConceptSet()
    {
        var vm = new MaintenanceDocumentViewModel
        {
            ControlConcept = new ControlConceptDefinition()
        };
        Assert.True(vm.SuggestDevicesFromControlConceptCommand.CanExecute(null));
    }

    [Fact]
    public void MaintenanceVm_SuggestCommand_SelectsMatchingDevices()
    {
        var vm = new MaintenanceDocumentViewModel
        {
            ControlConcept = new ControlConceptDefinition
            {
                Functions = new FunctionConfig
                {
                    ZuluftventilatorEnabled = true,
                    AbluftventilatorEnabled = false,
                },
            }
        };

        vm.SuggestDevicesFromControlConceptCommand.Execute(null);

        var zuluft = vm.AvailableDevices.First(d => d.Name == "Zuluftventilator");
        var abluft = vm.AvailableDevices.First(d => d.Name == "Abluftventilator");
        Assert.True(zuluft.IsSelected);
        Assert.False(abluft.IsSelected);
    }

    [Fact]
    public void MaintenanceVm_SuggestCommand_DeselectsNonMatchingDevices()
    {
        var vm = new MaintenanceDocumentViewModel();
        // Manually select all devices first
        vm.SelectAllDevicesCommand.Execute(null);

        // Disable the default-on flags (Abluftventilator, Filteralarm) so that
        // only the Zuluftventilator remains suggested.
        vm.ControlConcept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = true,
                AbluftventilatorEnabled = false,
            },
            Safety = new SafetyConfig { FilteralarmEnabled = false },
        };

        vm.SuggestDevicesFromControlConceptCommand.Execute(null);

        // All devices except Zuluftventilator should be deselected
        var selected = vm.AvailableDevices.Where(d => d.IsSelected).ToList();
        Assert.All(selected, d => Assert.Equal("Zuluftventilator", d.Name));
    }

    // ── InbetriebnahmeViewModel.SuggestMesspunkteFromControlConceptCommand ──

    [Fact]
    public void InbetriebnahmeVm_SuggestCommand_CannotExecute_WhenControlConceptIsNull()
    {
        var vm = new InbetriebnahmeViewModel();
        Assert.False(vm.SuggestMesspunkteFromControlConceptCommand.CanExecute(null));
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestCommand_CanExecute_WhenControlConceptSet()
    {
        var vm = new InbetriebnahmeViewModel
        {
            ControlConcept = new ControlConceptDefinition()
        };
        Assert.True(vm.SuggestMesspunkteFromControlConceptCommand.CanExecute(null));
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestCommand_PopulatesMesspunkte()
    {
        var vm = new InbetriebnahmeViewModel
        {
            ControlConcept = new ControlConceptDefinition
            {
                Functions = new FunctionConfig { ZuluftventilatorEnabled = true },
            }
        };

        vm.SuggestMesspunkteFromControlConceptCommand.Execute(null);

        Assert.NotEmpty(vm.Messpunkte);
        Assert.Contains(vm.Messpunkte, mp => mp.Bezeichnung == "Zuluftvolumenstrom");
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestCommand_ReplacesExistingMesspunkte()
    {
        var vm = new InbetriebnahmeViewModel
        {
            ControlConcept = new ControlConceptDefinition
            {
                Functions = new FunctionConfig { ZuluftventilatorEnabled = true },
            }
        };

        // Pre-populate with a manual entry
        vm.AddMesspunktCommand.Execute(null);
        vm.Messpunkte[0].Bezeichnung = "Manueller Punkt";

        vm.SuggestMesspunkteFromControlConceptCommand.Execute(null);

        Assert.DoesNotContain(vm.Messpunkte, mp => mp.Bezeichnung == "Manueller Punkt");
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestCommand_NumbersStartAtOne()
    {
        var vm = new InbetriebnahmeViewModel
        {
            ControlConcept = new ControlConceptDefinition
            {
                Functions = new FunctionConfig { ZuluftventilatorEnabled = true },
            }
        };

        vm.SuggestMesspunkteFromControlConceptCommand.Execute(null);

        Assert.Equal(1, vm.Messpunkte[0].Nr);
    }

    [Fact]
    public void InbetriebnahmeVm_CanSuggestFromControlConcept_FalseByDefault()
    {
        var vm = new InbetriebnahmeViewModel();
        Assert.False(vm.CanSuggestFromControlConcept);
    }

    [Fact]
    public void InbetriebnahmeVm_CanSuggestFromControlConcept_TrueAfterSet()
    {
        var vm = new InbetriebnahmeViewModel
        {
            ControlConcept = new ControlConceptDefinition()
        };
        Assert.True(vm.CanSuggestFromControlConcept);
    }

    [Fact]
    public void MaintenanceVm_CanSuggestFromControlConcept_FalseByDefault()
    {
        var vm = new MaintenanceDocumentViewModel();
        Assert.False(vm.CanSuggestFromControlConcept);
    }

    [Fact]
    public void MaintenanceVm_CanSuggestFromControlConcept_TrueAfterSet()
    {
        var vm = new MaintenanceDocumentViewModel
        {
            ControlConcept = new ControlConceptDefinition()
        };
        Assert.True(vm.CanSuggestFromControlConcept);
    }
}
