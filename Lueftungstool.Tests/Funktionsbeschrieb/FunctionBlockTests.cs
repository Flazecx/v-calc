using System.Linq;
using System.Text.Json;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests.Funktionsbeschrieb;

/// <summary>Stale-Erkennung für Funktionsbeschrieb-Overrides (reiner Helper).</summary>
public class TextBlockStalenessTests
{
    private static FunctionTextBlock Gen(string content, string heading = "H")
        => new() { SectionKey = "Fan", Heading = heading, Content = content };

    [Fact]
    public void NullOverride_IsNotStale()
        => Assert.False(TextBlockStaleness.IsStale(null, Gen("x")));

    [Fact]
    public void NullGenerated_IsNotStale()
        => Assert.False(TextBlockStaleness.IsStale(new TextBlockOverride { SectionKey = "Fan" }, null));

    [Fact]
    public void NullBaseline_LegacyOverride_IsNotStale()
    {
        var ovr = new TextBlockOverride { SectionKey = "Fan", Content = "manuell" };
        Assert.False(TextBlockStaleness.IsStale(ovr, Gen("egal")));
    }

    [Fact]
    public void BaselineMatchesGenerated_IsNotStale()
    {
        var ovr = new TextBlockOverride
        {
            SectionKey = "Fan",
            Content = "manuell",
            GeneratedContentBaseline = "original",
            GeneratedHeadingBaseline = "H",
        };
        Assert.False(TextBlockStaleness.IsStale(ovr, Gen("original")));
    }

    [Fact]
    public void GeneratedContentChanged_IsStale()
    {
        var ovr = new TextBlockOverride
        {
            SectionKey = "Fan",
            Content = "manuell",
            GeneratedContentBaseline = "original",
            GeneratedHeadingBaseline = "H",
        };
        Assert.True(TextBlockStaleness.IsStale(ovr, Gen("geaendert")));
    }

    [Fact]
    public void GeneratedHeadingChanged_IsStale()
    {
        var ovr = new TextBlockOverride
        {
            SectionKey = "Fan",
            GeneratedContentBaseline = "original",
            GeneratedHeadingBaseline = "Alt",
        };
        Assert.True(TextBlockStaleness.IsStale(ovr, Gen("original", heading: "Neu")));
    }
}

/// <summary>Verdrahtete Block-Generierung über die Rule-Pipeline.</summary>
public class ControlConceptGeneratorBlockTests
{
    [Fact]
    public void DefaultConcept_WithFan_ProducesFanBlock()
    {
        var concept = new ControlConceptDefinition();
        concept.Functions.ZuluftventilatorEnabled = true;

        var blocks = new ControlConceptGenerator().Generate(concept).GeneratedTextBlocks;

        var fan = blocks.SingleOrDefault(b => b.SectionKey == "Fan");
        Assert.NotNull(fan);
        Assert.Equal("Ventilatoren", fan!.Heading);
    }

    [Fact]
    public void NoFans_ProducesNoFanBlock()
    {
        var concept = new ControlConceptDefinition();
        concept.Functions.ZuluftventilatorEnabled = false;
        concept.Functions.AbluftventilatorEnabled = false;

        var blocks = new ControlConceptGenerator().Generate(concept).GeneratedTextBlocks;

        Assert.DoesNotContain(blocks, b => b.SectionKey == "Fan");
    }
}

/// <summary>Persistenz-Roundtrip der Stale-Baseline-Felder.</summary>
public class TextBlockOverrideDtoTests
{
    [Fact]
    public void RoundTrip_PreservesBaselineFields()
    {
        var dto = new TextBlockOverrideDto
        {
            SectionKey = "Fan",
            Content = "manuell",
            IsDeactivated = false,
            GeneratedContentBaseline = "original",
            GeneratedHeadingBaseline = "Ventilatoren",
        };

        var json = JsonSerializer.Serialize(dto);
        var back = JsonSerializer.Deserialize<TextBlockOverrideDto>(json);

        Assert.NotNull(back);
        Assert.Equal("original", back!.GeneratedContentBaseline);
        Assert.Equal("Ventilatoren", back.GeneratedHeadingBaseline);
        Assert.Equal("manuell", back.Content);
    }
}
