using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Rules;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Entry point for the control-concept generation pipeline.
/// <para>
/// Accepts a <see cref="ControlConceptDefinition"/> and runs a set of
/// <see cref="IControlRule"/> instances against it to produce a
/// <see cref="ControlGenerationResult"/> containing:
/// <list type="bullet">
///   <item>Ordered Funktionsbeschrieb text blocks (<see cref="ControlGenerationResult.GeneratedTextBlocks"/>)</item>
///   <item>Resolved interlocks / safety sequences (<see cref="ControlGenerationResult.GeneratedInterlocks"/>)</item>
///   <item>Non-fatal diagnostic warnings (<see cref="ControlGenerationResult.Warnings"/>)</item>
/// </list>
/// </para>
/// <para>
/// The generator has no UI dependencies and is safe to call from any context
/// (unit tests, background services, export pipelines).
/// </para>
/// <para>
/// To extend generation behaviour, implement <see cref="IControlRule"/> and
/// register the rule via <see cref="WithRule"/> or by providing a custom rule
/// list to the constructor.
/// </para>
/// </summary>
public sealed class ControlConceptGenerator
{
    private readonly IReadOnlyList<IControlRule> _rules;

    // ── Default rule set ─────────────────────────────────────────────────────

    /// <summary>
    /// The default ordered set of rules applied when no custom rule list is provided.
    /// Rules are applied in the order they appear in this list.
    /// </summary>
    public static IReadOnlyList<IControlRule> DefaultRules { get; } = new List<IControlRule>
    {
        new FanRule(),
        new HeatRecoveryRule(),
        new HeatingCoilRule(),
        new CoolingCoilRule(),
        new HumidifierRule(),
        new FrostProtectionRule(),
        new BrandfallRule(),
        new FilterMonitoringRule(),
        new FanStartStopRule(),
        new Co2ControlRule(),
        new PresenceRule(),
    };

    // ── Constructors ─────────────────────────────────────────────────────────

    /// <summary>Creates a generator using the <see cref="DefaultRules"/>.</summary>
    public ControlConceptGenerator()
        : this(DefaultRules) { }

    /// <summary>Creates a generator using a custom rule set.</summary>
    /// <param name="rules">Rules to apply, in the desired execution order.</param>
    public ControlConceptGenerator(IReadOnlyList<IControlRule> rules)
    {
        _rules = rules;
    }

    // ── Fluent builder ───────────────────────────────────────────────────────

    /// <summary>
    /// Returns a new <see cref="ControlConceptGenerator"/> with
    /// <paramref name="rule"/> appended to the current rule list.
    /// </summary>
    public ControlConceptGenerator WithRule(IControlRule rule)
    {
        var combined = new List<IControlRule>(_rules) { rule };
        return new ControlConceptGenerator(combined);
    }

    // ── Main entry point ─────────────────────────────────────────────────────

    /// <summary>
    /// Runs all registered rules against <paramref name="concept"/> and
    /// returns the aggregated <see cref="ControlGenerationResult"/>.
    /// </summary>
    /// <param name="concept">
    /// The control-concept definition that serves as input for all rules.
    /// </param>
    /// <returns>
    /// A fully populated <see cref="ControlGenerationResult"/>; never <c>null</c>.
    /// </returns>
    public ControlGenerationResult Generate(ControlConceptDefinition concept)
    {
        var ctx = new ControlGenerationContext();

        foreach (var rule in _rules)
            rule.Apply(concept, ctx);

        return ctx.Build();
    }
}
