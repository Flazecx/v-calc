using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Rules;

namespace Lueftungstool.Tests;

public class ControlConceptGeneratorTests
{
    // ── Helper: minimal concept with supply fan only ──────────────────────────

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

    // ── ControlConceptGenerator.Generate – basic contract ────────────────────

    [Fact]
    public void Generate_EmptyConcept_ReturnsEmptyResult()
    {
        var generator = new ControlConceptGenerator();
        var concept   = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled  = false,
                AbluftventilatorEnabled  = false,
                HeizregisterEnabled      = false,
                KuehlregisterEnabled     = false,
                BefeuchterEnabled        = false,
                WrgEnabled               = false,
                Co2RegelungEnabled       = false,
                AnwesenheitEnabled       = false,
            },
            Safety = new SafetyConfig
            {
                FrostschutzEnabled  = false,
                BrandfallEnabled    = false,
                FilteralarmEnabled  = false,
            },
            OperatingMode = new OperatingModeConfig
            {
                Startlogik = StartlogikTyp.Manuell,
            },
        };

        var result = generator.Generate(concept);

        Assert.NotNull(result);
        Assert.Empty(result.GeneratedTextBlocks);
        Assert.Empty(result.GeneratedInterlocks);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Generate_ReturnsNonNullResult()
    {
        var result = new ControlConceptGenerator().Generate(new ControlConceptDefinition());
        Assert.NotNull(result);
    }

    // ── FanRule ───────────────────────────────────────────────────────────────

    [Fact]
    public void FanRule_NoFans_GeneratesNothing()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = false,
                AbluftventilatorEnabled = false,
            },
        };
        var result = new ControlConceptGenerator(new[] { new FanRule() }).Generate(concept);

        Assert.Empty(result.GeneratedTextBlocks);
    }

    [Fact]
    public void FanRule_GeneratesTextBlock()
    {
        var concept = FanOnlyConcept();
        var result  = new ControlConceptGenerator(new[] { new FanRule() }).Generate(concept);

        Assert.Single(result.GeneratedTextBlocks);
        Assert.Equal("Fan", result.GeneratedTextBlocks[0].SectionKey);
        Assert.Equal("FanRule", result.GeneratedTextBlocks[0].SourceKey);
    }

    [Fact]
    public void FanRule_GeneratesFanFaultInterlock()
    {
        var concept = FanOnlyConcept();
        var result  = new ControlConceptGenerator(new[] { new FanRule() }).Generate(concept);

        Assert.Contains(result.GeneratedInterlocks,
            i => i.SourceKey == "FanRule" && i.Severity == InterlockSeverity.Alarm);
    }

    // ── HeatingCoilRule ───────────────────────────────────────────────────────

    [Fact]
    public void HeatingCoilRule_NotEnabled_GeneratesNothing()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { HeizregisterEnabled = false },
        };
        var result = new ControlConceptGenerator(new[] { new HeatingCoilRule() }).Generate(concept);

        Assert.Empty(result.GeneratedTextBlocks);
    }

    // ── HeatRecoveryRule ──────────────────────────────────────────────────────

    [Fact]
    public void HeatRecoveryRule_NotEnabled_GeneratesNothing()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { WrgEnabled = false },
        };
        var result = new ControlConceptGenerator(new[] { new HeatRecoveryRule() }).Generate(concept);

        Assert.Empty(result.GeneratedTextBlocks);
    }

    // ── FrostProtectionRule ───────────────────────────────────────────────────

    [Fact]
    public void FrostProtectionRule_Enabled_GeneratesSafetyInterlock()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { FrostschutzEnabled = true },
            Functions = new FunctionConfig { HeizregisterEnabled = true },
        };
        var result = new ControlConceptGenerator(new[] { new FrostProtectionRule() }).Generate(concept);

        Assert.Contains(result.GeneratedInterlocks,
            i => i.Severity == InterlockSeverity.Safety && i.SourceKey == "FrostProtectionRule");
    }

    // ── BrandfallRule ─────────────────────────────────────────────────────────

    [Fact]
    public void BrandfallRule_NotEnabled_GeneratesNothing()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { BrandfallEnabled = false },
        };
        var result = new ControlConceptGenerator(new[] { new BrandfallRule() }).Generate(concept);

        Assert.Empty(result.GeneratedTextBlocks);
    }

    // ── FilterMonitoringRule ──────────────────────────────────────────────────

    [Fact]
    public void FilterMonitoringRule_NoFans_ProducesWarning()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { ZuluftventilatorEnabled = false, AbluftventilatorEnabled = false },
            Safety    = new SafetyConfig   { FilteralarmEnabled = true },
        };
        var result = new ControlConceptGenerator(new[] { new FilterMonitoringRule() }).Generate(concept);

        Assert.Empty(result.GeneratedTextBlocks);
        Assert.Single(result.Warnings);
    }

    // ── Co2ControlRule ────────────────────────────────────────────────────────

    [Fact]
    public void Co2ControlRule_Enabled_GeneratesWarningAndAlarmInterlocks()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { Co2RegelungEnabled = true },
        };
        var result = new ControlConceptGenerator(new[] { new Co2ControlRule() }).Generate(concept);

        Assert.Contains(result.GeneratedInterlocks,
            i => i.Severity == InterlockSeverity.Warning && i.SourceKey == "Co2ControlRule");
        Assert.Contains(result.GeneratedInterlocks,
            i => i.Severity == InterlockSeverity.Alarm   && i.SourceKey == "Co2ControlRule");
    }

    // ── FanStartStopRule ──────────────────────────────────────────────────────

    [Fact]
    public void FanStartStopRule_Manual_GeneratesNothing()
    {
        var concept = new ControlConceptDefinition
        {
            OperatingMode = new OperatingModeConfig { Startlogik = StartlogikTyp.Manuell },
        };
        var result = new ControlConceptGenerator(new[] { new FanStartStopRule() }).Generate(concept);

        Assert.Empty(result.GeneratedTextBlocks);
    }

    // ── Text block ordering ───────────────────────────────────────────────────

    [Fact]
    public void Generate_TextBlocksAreOrderedBySortOrder()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = true,
                HeizregisterEnabled     = true,
            },
        };

        var result = new ControlConceptGenerator(new IControlRule[]
        {
            new HeatingCoilRule(), // sortOrder 200
            new FanRule(),         // sortOrder 100 – registered second but should come first
        }).Generate(concept);

        var orders = result.GeneratedTextBlocks.Select(b => b.SortOrder).ToList();
        Assert.Equal(orders.OrderBy(x => x).ToList(), orders);
    }

    // ── ControlGenerationResult model ─────────────────────────────────────────

    [Fact]
    public void ControlGenerationResult_DefaultsToEmptyCollections()
    {
        var result = new ControlGenerationResult();
        Assert.NotNull(result.GeneratedTextBlocks);
        Assert.NotNull(result.GeneratedInterlocks);
        Assert.NotNull(result.Warnings);
    }

    // ── FunctionTextBlock model ────────────────────────────────────────────────

    [Fact]
    public void FunctionTextBlock_DefaultsAreEmpty()
    {
        var block = new FunctionTextBlock();
        Assert.Equal(string.Empty, block.SectionKey);
        Assert.Equal(string.Empty, block.Heading);
        Assert.Equal(string.Empty, block.Content);
        Assert.Equal(string.Empty, block.SourceKey);
        Assert.Equal(0, block.SortOrder);
    }

    // ── ResolvedInterlock model ────────────────────────────────────────────────

    [Fact]
    public void ResolvedInterlock_DefaultsAreEmpty()
    {
        var interlock = new ResolvedInterlock();
        Assert.Equal(string.Empty, interlock.Description);
        Assert.Equal(string.Empty, interlock.Condition);
        Assert.Equal(string.Empty, interlock.Action);
        Assert.Equal(string.Empty, interlock.SourceKey);
        Assert.Equal(InterlockSeverity.Warning, interlock.Severity);
    }

    // ── WithRule (fluent) ─────────────────────────────────────────────────────

    [Fact]
    public void WithRule_AppendsRule()
    {
        var concept = FanOnlyConcept();

        var baseResult = new ControlConceptGenerator(Array.Empty<IControlRule>()).Generate(concept);
        Assert.Empty(baseResult.GeneratedTextBlocks);

        var extended = new ControlConceptGenerator(Array.Empty<IControlRule>())
            .WithRule(new FanRule());
        var extResult = extended.Generate(concept);
        Assert.Contains(extResult.GeneratedTextBlocks, b => b.SourceKey == "FanRule");
    }

    // ── DefaultRules ──────────────────────────────────────────────────────────

    [Fact]
    public void DefaultRules_ContainsAllExpectedRuleTypes()
    {
        var ruleKeys = ControlConceptGenerator.DefaultRules.Select(r => r.Key).ToHashSet();

        Assert.Contains("FanRule",             ruleKeys);
        Assert.Contains("HeatingCoilRule",     ruleKeys);
        Assert.Contains("CoolingCoilRule",     ruleKeys);
        Assert.Contains("HumidifierRule",      ruleKeys);
        Assert.Contains("HeatRecoveryRule",    ruleKeys);
        Assert.Contains("FrostProtectionRule", ruleKeys);
        Assert.Contains("BrandfallRule",       ruleKeys);
        Assert.Contains("FilterMonitoringRule",ruleKeys);
        Assert.Contains("Co2ControlRule",      ruleKeys);
        Assert.Contains("PresenceRule",        ruleKeys);
        Assert.Contains("FanStartStopRule",    ruleKeys);
    }

    // ── Full integration: default generator with a rich concept ───────────────

    [Fact]
    public void Generate_FullConcept_ProducesTextBlocksAndInterlocks()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = true,
                AbluftventilatorEnabled = true,
                HeizregisterEnabled     = true,
                KuehlregisterEnabled    = true,
                BefeuchterEnabled       = true,
                WrgEnabled              = true,
                Co2RegelungEnabled      = true,
                AnwesenheitEnabled      = true,
            },
            Safety = new SafetyConfig
            {
                FrostschutzEnabled = true,
                BrandfallEnabled   = true,
                FilteralarmEnabled = true,
            },
            OperatingMode = new OperatingModeConfig
            {
                Startlogik = StartlogikTyp.Zeitprogramm,
            },
        };

        var result = new ControlConceptGenerator().Generate(concept);

        Assert.NotEmpty(result.GeneratedTextBlocks);
        Assert.NotEmpty(result.GeneratedInterlocks);
    }
}
