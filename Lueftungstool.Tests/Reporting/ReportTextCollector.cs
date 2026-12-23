using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using System.Text;

namespace Lueftungstool.Tests.Reporting;

/// <summary>
/// Sammelt allen sichtbaren Text (inkl. Tabellen) aus einem MigraDoc-Dokument —
/// gemeinsamer Helfer für Report-Rendering-Tests.
/// </summary>
internal static class ReportTextCollector
{
    public static string CollectText(Document doc, bool includeHeadersFooters = false)
    {
        var sb = new StringBuilder();
        foreach (Section? sec in doc.Sections)
        {
            if (sec is null) continue;
            CollectElements(sec.Elements, sb);
            if (includeHeadersFooters)
            {
                CollectElements(sec.Footers.Primary.Elements, sb);
                CollectElements(sec.Headers.Primary.Elements, sb);
            }
        }
        return sb.ToString();
    }

    private static void CollectElements(DocumentElements elements, StringBuilder sb)
    {
        foreach (DocumentObject? obj in elements)
            Collect(obj, sb);
    }

    private static void Collect(DocumentObject? obj, StringBuilder sb)
    {
        switch (obj)
        {
            case Text t:
                sb.Append(t.Content).Append(' ');
                break;
            case Paragraph p:
                foreach (DocumentObject? e in p.Elements)
                    Collect(e, sb);
                sb.Append('\n');
                break;
            case FormattedText ft:
                foreach (DocumentObject? e in ft.Elements)
                    Collect(e, sb);
                break;
            case Hyperlink h:
                foreach (DocumentObject? e in h.Elements)
                    Collect(e, sb);
                break;
            case Table table:
                foreach (Row? row in table.Rows)
                {
                    if (row is null) continue;
                    foreach (Cell? cell in row.Cells)
                    {
                        if (cell is not null)
                            CollectElements(cell.Elements, sb);
                    }
                }
                break;
        }
    }
}
