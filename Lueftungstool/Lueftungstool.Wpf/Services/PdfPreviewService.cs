using System.IO;

namespace Lueftungstool.Wpf.Services;

public interface IPdfPreviewService
{
    /// <summary>
    /// Generiert eine temporäre PDF und öffnet sie im System-Viewer.
    /// Gibt den Temp-Pfad zurück.
    /// </summary>
    string? GenerateAndPreview(Func<string> generatePdf);

    /// <summary>Räumt temporäre Preview-Dateien auf.</summary>
    void CleanupTempFiles();
}

public class PdfPreviewService : IPdfPreviewService
{
    private readonly List<string> _tempFiles = new();

    public string? GenerateAndPreview(Func<string> generatePdfToPath)
    {
        try
        {
            // generatePdfToPath gibt den Pfad der generierten PDF zurück
            var path = generatePdfToPath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;

            _tempFiles.Add(path);

            // Im System-PDF-Viewer öffnen
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            };
            System.Diagnostics.Process.Start(psi);

            return path;
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "PDF-Vorschau fehlgeschlagen");
            return null;
        }
    }

    public void CleanupTempFiles()
    {
        foreach (var f in _tempFiles)
        {
            try { if (File.Exists(f)) File.Delete(f); }
            catch (Exception ex) { Serilog.Log.Debug(ex, "PDF-Tempdatei konnte nicht gelöscht werden: {Path}", f); }
        }
        _tempFiles.Clear();
    }
}
