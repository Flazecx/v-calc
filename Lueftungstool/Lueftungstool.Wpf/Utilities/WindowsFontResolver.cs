using PdfSharp.Fonts;
using System;
using System.IO;

namespace Lueftungstool.Wpf.Utilities;

/// <summary>
/// Font-Resolver für PDFsharp 6.x – liest Schriften aus dem
/// Windows-Fonts-Verzeichnis (C:\Windows\Fonts).
/// </summary>
public sealed class WindowsFontResolver : IFontResolver
{
    private static readonly string FontDir =
        Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        var key = MapToFileName(familyName, isBold, isItalic);
        return new FontResolverInfo(key);
    }

    public byte[]? GetFont(string faceName)
    {
        var path = Path.Combine(FontDir, faceName);
        if (File.Exists(path))
            return File.ReadAllBytes(path);

        // Fallback: absoluter Pfad
        if (File.Exists(faceName))
            return File.ReadAllBytes(faceName);

        return null;
    }

    private static string MapToFileName(string familyName, bool isBold, bool isItalic)
    {
        // Normalisierung
        var family = familyName.Trim();

        return family.ToLowerInvariant() switch
        {
            "calibri" => (isBold, isItalic) switch
            {
                (true, true)   => "calibriz.ttf",
                (true, false)  => "calibrib.ttf",
                (false, true)  => "calibrii.ttf",
                _              => "calibri.ttf",
            },
            "arial" => (isBold, isItalic) switch
            {
                (true, true)   => "arialbi.ttf",
                (true, false)  => "arialbd.ttf",
                (false, true)  => "ariali.ttf",
                _              => "arial.ttf",
            },
            "times new roman" => (isBold, isItalic) switch
            {
                (true, true)   => "timesbi.ttf",
                (true, false)  => "timesbd.ttf",
                (false, true)  => "timesi.ttf",
                _              => "times.ttf",
            },
            "courier new" => (isBold, isItalic) switch
            {
                (true, true)   => "courbi.ttf",
                (true, false)  => "courbd.ttf",
                (false, true)  => "couri.ttf",
                _              => "cour.ttf",
            },
            "segoe ui" => (isBold, isItalic) switch
            {
                (true, true)   => "segoeuiz.ttf",
                (true, false)  => "segoeuib.ttf",
                (false, true)  => "segoeuii.ttf",
                _              => "segoeui.ttf",
            },
            // Zeichen, die den Textschriften fehlen (Ankreuzkästchen); nur ein Schnitt vorhanden
            "segoe ui symbol" when File.Exists(Path.Combine(FontDir, "seguisym.ttf")) => "seguisym.ttf",
            // Fallback: Arial
            _ => (isBold, isItalic) switch
            {
                (true, true)   => "arialbi.ttf",
                (true, false)  => "arialbd.ttf",
                (false, true)  => "ariali.ttf",
                _              => "arial.ttf",
            },
        };
    }
}
