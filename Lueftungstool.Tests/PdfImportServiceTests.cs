using System.IO;
using Lueftungstool.Wpf.Services.Schema;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Lueftungstool.Tests;

/// <summary>
/// Integrationstest für den Vektor-PDF-Import: ein per PDFsharp erzeugtes Rechteck
/// wird mit <see cref="PdfImportService"/> als Linien zurückgelesen.
/// </summary>
public class PdfImportServiceTests
{
    private static string WriteRectanglePdf(double x, double y, double w, double h)
    {
        var path = Path.Combine(Path.GetTempPath(), $"vcalc_pdftest_{System.Guid.NewGuid():N}.pdf");

        var doc = new PdfDocument();
        var page = doc.AddPage();
        page.Width = XUnit.FromPoint(x + w + 100);
        page.Height = XUnit.FromPoint(y + h + 100);

        using (var gfx = XGraphics.FromPdfPage(page))
        {
            // Geschlossenes Rechteck → vier Wand-Segmente (kein Font nötig).
            gfx.DrawRectangle(new XPen(XColors.Black, 1), x, y, w, h);
        }

        doc.Save(path);
        return path;
    }

    [Fact]
    public void Import_ExtractsRectangleLines_WithBoundingBox()
    {
        var path = WriteRectanglePdf(100, 100, 200, 150);
        try
        {
            var plan = new PdfImportService().Import(path);

            Assert.True(plan.Lines.Count >= 4, $"erwartet ≥4 Linien, war {plan.Lines.Count}");
            // Bounding-Box in PDF-Punkten ≈ Rechteckgrösse.
            Assert.Equal(200.0, plan.OriginalWidthMm, 0);
            Assert.Equal(150.0, plan.OriginalHeightMm, 0);
        }
        finally
        {
            File.Delete(path);
        }
    }

}
