using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using Lueftungstool.Wpf.Utilities;
using System;
using System.IO;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

public static class MigraDocPdfRenderer     
{
    private static bool _fontResolverSet;

    public static void SavePdf(Document doc, string filename)
    {
        if (!_fontResolverSet)
        {
            GlobalFontSettings.FontResolver = new WindowsFontResolver();
            _fontResolverSet = true;
        }

        var pdf = new PdfDocumentRenderer
        {
            Document = doc
        };

        pdf.RenderDocument();

        // Falls die Datei gesperrt ist (z.B. von einem PDF-Viewer geöffnet),
        // automatisch einen alternativen Dateinamen verwenden.
        try
        {
            pdf.Save(filename);
        }
        catch (IOException)
        {
            var dir = Path.GetDirectoryName(filename) ?? ".";
            var name = Path.GetFileNameWithoutExtension(filename);
            var ext = Path.GetExtension(filename);
            var alt = Path.Combine(dir, $"{name}_{DateTime.Now:HHmmss}{ext}");
            pdf.Save(alt);
            throw new IOException(
                $"Die Datei '{filename}' ist durch einen anderen Prozess gesperrt. " +
                $"PDF wurde stattdessen gespeichert als: '{alt}'");
        }
    }

}
