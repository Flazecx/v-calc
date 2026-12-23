using Lueftungstool.Wpf.Services.Import.Models;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Interface for Excel file import providers.
/// Implementations read Excel files and produce raw import sessions.
/// </summary>
public interface IExcelImportProvider
{
    /// <summary>
    /// Imports a material list from an Excel file.
    /// </summary>
    /// <param name="filePath">Absolute path to the Excel file.</param>
    /// <param name="sourceType">Source type identifier (e.g., "CAD Excel", "Manual Excel").</param>
    /// <param name="anlageId">Optional Anlage identifier to associate with this import.</param>
    /// <returns>A material import session with all raw data and validation messages.</returns>
    Task<MaterialImportSession> ImportFromExcelAsync(string filePath, string sourceType, string? anlageId = null);
}
