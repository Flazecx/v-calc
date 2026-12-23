using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Compares before/after snapshots of plant data collections and produces a list of
/// <see cref="ChangeImpactEntry"/> instances that describe what has changed.
/// <para>
/// The service is UI-independent and fully testable without a WPF application context.
/// </para>
/// </summary>
public static class PlantComponentDiffService
{
    // ── Component diff ────────────────────────────────────────────────────

    /// <summary>
    /// Computes the diff between two component lists and returns impact entries
    /// describing which components were added or removed.
    /// </summary>
    /// <param name="before">Component registry snapshot <em>before</em> the change.</param>
    /// <param name="after">Component registry snapshot <em>after</em> the change.</param>
    /// <returns>
    /// A read-only list of <see cref="ChangeImpactEntry"/> instances, with added entries
    /// marked <c>"+"</c> (<see cref="ChangeImpactSeverity.Info"/>) and removed entries
    /// marked <c>"−"</c> (<see cref="ChangeImpactSeverity.Notice"/>).
    /// </returns>
    public static IReadOnlyList<ChangeImpactEntry> DiffComponents(
        IEnumerable<PlantComponentEntry> before,
        IEnumerable<PlantComponentEntry> after)
    {
        var beforeNames = before.Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var afterNames  = after.Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var impacts = new List<ChangeImpactEntry>();

        foreach (var name in afterNames.Except(beforeNames, StringComparer.OrdinalIgnoreCase))
            impacts.Add(new ChangeImpactEntry
            {
                Category   = ChangeImpactCategory.Component,
                Severity   = ChangeImpactSeverity.Info,
                KindSymbol = "+",
                Subject    = name,
                Causality  = ChangeImpactCausality.Direct,
            });

        foreach (var name in beforeNames.Except(afterNames, StringComparer.OrdinalIgnoreCase))
            impacts.Add(new ChangeImpactEntry
            {
                Category   = ChangeImpactCategory.Component,
                Severity   = ChangeImpactSeverity.Notice,
                KindSymbol = "−",
                Subject    = name,
                Causality  = ChangeImpactCausality.Direct,
            });

        return impacts.AsReadOnly();
    }

    // ── IO diff ───────────────────────────────────────────────────────────

    /// <summary>
    /// Computes the diff between two I/O entry lists and returns impact entries
    /// describing which IO points were added or removed.
    /// </summary>
    /// <param name="before">IO list snapshot <em>before</em> the change.</param>
    /// <param name="after">IO list snapshot <em>after</em> the change.</param>
    /// <returns>
    /// A read-only list of <see cref="ChangeImpactEntry"/> instances keyed by IO tag.
    /// </returns>
    public static IReadOnlyList<ChangeImpactEntry> DiffIo(
        IEnumerable<IoEntry> before,
        IEnumerable<IoEntry> after)
    {
        var beforeDict = new Dictionary<string, IoEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in before)
            beforeDict.TryAdd(e.Tag, e);

        var afterDict = new Dictionary<string, IoEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in after)
            afterDict.TryAdd(e.Tag, e);

        var impacts = new List<ChangeImpactEntry>();

        foreach (var (tag, entry) in afterDict)
        {
            if (!beforeDict.ContainsKey(tag))
                impacts.Add(new ChangeImpactEntry
                {
                    Category   = ChangeImpactCategory.Io,
                    Severity   = ChangeImpactSeverity.Info,
                    KindSymbol = "+",
                    Subject    = FormatIoSubject(entry),
                    Causality  = ChangeImpactCausality.Indirect,
                });
        }

        foreach (var (tag, entry) in beforeDict)
        {
            if (!afterDict.ContainsKey(tag))
                impacts.Add(new ChangeImpactEntry
                {
                    Category   = ChangeImpactCategory.Io,
                    Severity   = ChangeImpactSeverity.Notice,
                    KindSymbol = "−",
                    Subject    = FormatIoSubject(entry),
                    Causality  = ChangeImpactCausality.Indirect,
                });
        }

        return impacts.AsReadOnly();
    }

    /// <summary>
    /// Formats the subject string for an IO impact entry.
    /// When signal type and description are available the result looks like
    /// <c>"AI Temperaturfühler"</c>; otherwise falls back to the raw tag.
    /// </summary>
    private static string FormatIoSubject(IoEntry entry)
    {
        var signalType = entry.IoTyp; // AI, AO, DI, DO, or "?"
        var label = !string.IsNullOrWhiteSpace(entry.Bezeichnung)
            ? entry.Bezeichnung
            : entry.Tag;

        return signalType is not "?"
            ? $"{signalType} {label}"
            : label;
    }

    // ── Function text diff ────────────────────────────────────────────────

    /// <summary>
    /// Computes the diff between two function text block lists and returns impact entries
    /// describing which text blocks were added or removed.
    /// The comparison is based on <see cref="FunctionTextBlock.SectionKey"/>.
    /// </summary>
    /// <param name="before">Text block list snapshot <em>before</em> the change.</param>
    /// <param name="after">Text block list snapshot <em>after</em> the change.</param>
    /// <returns>
    /// A read-only list of <see cref="ChangeImpactEntry"/> instances keyed by section heading.
    /// </returns>
    public static IReadOnlyList<ChangeImpactEntry> DiffFunctionTexts(
        IEnumerable<FunctionTextBlock> before,
        IEnumerable<FunctionTextBlock> after)
    {
        var beforeList = before.ToList();
        var afterList  = after.ToList();

        var beforeKeys = beforeList.Select(e => e.SectionKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var afterKeys  = afterList.Select(e => e.SectionKey).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var impacts = new List<ChangeImpactEntry>();

        foreach (var key in afterKeys.Except(beforeKeys, StringComparer.OrdinalIgnoreCase))
        {
            var block = afterList.First(e => string.Equals(e.SectionKey, key, StringComparison.OrdinalIgnoreCase));
            impacts.Add(new ChangeImpactEntry
            {
                Category   = ChangeImpactCategory.FunctionText,
                Severity   = ChangeImpactSeverity.Info,
                KindSymbol = "+",
                Subject    = string.IsNullOrEmpty(block.Heading) ? key : block.Heading,
                Causality  = ChangeImpactCausality.Indirect,
            });
        }

        foreach (var key in beforeKeys.Except(afterKeys, StringComparer.OrdinalIgnoreCase))
        {
            var block = beforeList.First(e => string.Equals(e.SectionKey, key, StringComparison.OrdinalIgnoreCase));
            impacts.Add(new ChangeImpactEntry
            {
                Category   = ChangeImpactCategory.FunctionText,
                Severity   = ChangeImpactSeverity.Notice,
                KindSymbol = "−",
                Subject    = string.IsNullOrEmpty(block.Heading) ? key : block.Heading,
                Causality  = ChangeImpactCausality.Indirect,
            });
        }

        return impacts.AsReadOnly();
    }

    // ── Combined diff ─────────────────────────────────────────────────────

    /// <summary>
    /// Combines component and IO diffs into a single ordered list of impact entries.
    /// </summary>
    /// <param name="componentsBefore">Component registry snapshot before the change.</param>
    /// <param name="componentsAfter">Component registry snapshot after the change.</param>
    /// <param name="ioBefore">IO list snapshot before the change.</param>
    /// <param name="ioAfter">IO list snapshot after the change.</param>
    /// <returns>
    /// A flat read-only list combining all component and IO diffs in order.
    /// </returns>
    public static IReadOnlyList<ChangeImpactEntry> DiffAll(
        IEnumerable<PlantComponentEntry> componentsBefore,
        IEnumerable<PlantComponentEntry> componentsAfter,
        IEnumerable<IoEntry> ioBefore,
        IEnumerable<IoEntry> ioAfter)
        => DiffComponents(componentsBefore, componentsAfter)
            .Concat(DiffIo(ioBefore, ioAfter))
            .ToList()
            .AsReadOnly();
}
