using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Mutable accumulator passed to each <see cref="IControlRule"/> during generation.
/// Rules call the Add* methods to register their contributions; the generator
/// converts the context into a <see cref="ControlGenerationResult"/> via <see cref="Build"/>.
/// </summary>
public sealed class ControlGenerationContext
{
    private readonly List<FunctionTextBlock> _textBlocks = new();
    private readonly List<ResolvedInterlock> _interlocks = new();
    private readonly List<string> _warnings = new();

    // Hinweis: Früher gab es hier zusätzlich AddIoPoint(...). Die dort erzeugten
    // Einträge wurden nie konsumiert — die massgebliche I/O-Liste entsteht
    // ausschliesslich in IoListGenerator. Ausgebaut 2026-07-03.

    // ── Text blocks ──────────────────────────────────────────────────────────

    /// <summary>Adds a generated text block for the Funktionsbeschrieb.</summary>
    public void AddTextBlock(FunctionTextBlock block) => _textBlocks.Add(block);

    /// <summary>Convenience overload for adding a text block inline.</summary>
    public void AddTextBlock(int sortOrder, string sectionKey, string heading,
        string content, string sourceKey)
        => _textBlocks.Add(new FunctionTextBlock
        {
            SortOrder = sortOrder,
            SectionKey = sectionKey,
            Heading = heading,
            Content = content,
            SourceKey = sourceKey,
        });

    // ── Interlocks ───────────────────────────────────────────────────────────

    /// <summary>Adds a resolved interlock or safety action.</summary>
    public void AddInterlock(ResolvedInterlock interlock) => _interlocks.Add(interlock);

    /// <summary>Convenience overload for adding an interlock inline.</summary>
    public void AddInterlock(string description, string condition, string action,
        InterlockSeverity severity, string sourceKey)
        => _interlocks.Add(new ResolvedInterlock
        {
            Description = description,
            Condition = condition,
            Action = action,
            Severity = severity,
            SourceKey = sourceKey,
        });

    // ── Warnings ─────────────────────────────────────────────────────────────

    /// <summary>Adds a non-fatal diagnostic warning.</summary>
    public void AddWarning(string message) => _warnings.Add(message);

    // ── Build ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Materialises the accumulated contributions into an immutable
    /// <see cref="ControlGenerationResult"/>.
    /// </summary>
    public ControlGenerationResult Build() => new()
    {
        GeneratedTextBlocks = new List<FunctionTextBlock>(
            _textBlocks.OrderBy(b => b.SortOrder)),
        GeneratedInterlocks = new List<ResolvedInterlock>(_interlocks),
        Warnings            = new List<string>(_warnings),
    };
}

/// <summary>
/// A single rule that derives text blocks and/or interlocks from
/// a <see cref="ControlConceptDefinition"/>.
/// Implement this interface to add new generation logic without modifying the
/// main <c>ControlConceptGenerator</c>.
/// </summary>
public interface IControlRule
{
    /// <summary>
    /// Unique key identifying this rule (e.g. "FanRule.Supply").
    /// Used as the default <c>SourceKey</c> on generated artefacts.
    /// </summary>
    string Key { get; }

    /// <summary>
    /// Evaluates the rule against <paramref name="concept"/> and registers
    /// any generated artefacts with <paramref name="context"/>.
    /// The method is a no-op when the rule's prerequisite flags are not set.
    /// </summary>
    void Apply(ControlConceptDefinition concept, ControlGenerationContext context);
}
