using System.Collections.Generic;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// The complete generated output produced by <c>ControlConceptGenerator</c>
/// from a single <see cref="ControlConceptDefinition"/>.
/// </summary>
public class ControlGenerationResult
{
    // Hinweis: Früher gab es hier zusätzlich "GeneratedIoPoints". Diese Liste
    // wurde nie konsumiert — die massgebliche I/O-Liste entsteht ausschliesslich
    // in IoListGenerator (SchemaViewModel.UpdateIoList). Ausgebaut 2026-07-03.

    /// <summary>
    /// Ordered text blocks for the Funktionsbeschrieb (functional description).
    /// Sort by <see cref="FunctionTextBlock.SortOrder"/> to obtain the final document order.
    /// </summary>
    public List<FunctionTextBlock> GeneratedTextBlocks { get; set; } = new();

    /// <summary>
    /// Resolved interlocks, safety sequences, and operational messages.
    /// </summary>
    public List<ResolvedInterlock> GeneratedInterlocks { get; set; } = new();

    /// <summary>
    /// Non-fatal diagnostic messages produced during generation
    /// (e.g. missing configuration, ambiguous settings).
    /// </summary>
    public List<string> Warnings { get; set; } = new();
}
