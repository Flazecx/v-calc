using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import.Models;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Interface for classifying imported CAD rows into normalized categories.
/// </summary>
public interface ICadRowClassifier
{
    /// <summary>
    /// Classifies a raw imported row into a normalized CadRowCategory.
    /// Uses column values, designation patterns, and heuristics to determine
    /// the most appropriate category.
    /// </summary>
    /// <param name="row">The raw imported row to classify.</param>
    /// <param name="columnNames">All column names from the import session.</param>
    /// <returns>The classified category for this row.</returns>
    CadRowCategory Classify(MaterialImportRow row, IReadOnlyList<string> columnNames);
}
