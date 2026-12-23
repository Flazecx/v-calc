using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lueftungstool.Wpf.Services;

/// <summary>Ein mitgeliefertes Beispielprojekt.</summary>
public sealed record SampleProject(string Name, string Path);

/// <summary>
/// Findet die mitgelieferten Beispielprojekte (Ordner "Beispiele" neben der EXE;
/// beim Installer aus {app}\Beispiele, im Dev-Build aus dem Output-Ordner) und
/// erstellt beim Öffnen eine Arbeitskopie in den Dokumenten des Benutzers,
/// damit das Original unverändert bleibt.
/// </summary>
public static class SampleProjectLocator
{
    public static IReadOnlyList<SampleProject> FindSamples()
    {
        foreach (var baseDir in CandidateBaseDirs())
        {
            var dir = Path.Combine(baseDir, "Beispiele");
            if (!Directory.Exists(dir)) continue;

            var samples = Directory.EnumerateFiles(dir, "*.vcalc")
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Select(f => new SampleProject(Path.GetFileNameWithoutExtension(f), f))
                .ToList();
            if (samples.Count > 0) return samples;
        }
        return Array.Empty<SampleProject>();
    }

    /// <summary>
    /// Kopiert das Beispiel in einen beschreibbaren Benutzerordner und liefert
    /// den Pfad der Arbeitskopie. Eine vorhandene Kopie wird nicht überschrieben
    /// (der Benutzer könnte darin gearbeitet haben) — sie wird direkt geöffnet.
    /// </summary>
    public static string PrepareWorkingCopy(SampleProject sample)
    {
        var targetDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "v-calc", "Beispiele");
        Directory.CreateDirectory(targetDir);

        var target = Path.Combine(targetDir, Path.GetFileName(sample.Path));
        if (!File.Exists(target))
            File.Copy(sample.Path, target);
        return target;
    }

    private static IEnumerable<string> CandidateBaseDirs()
    {
        // Echte EXE-Position (beim SingleFile-Publish ist BaseDirectory der
        // Extraktions-Ordner, die Beispiele liegen aber neben der EXE).
        var processDir = Path.GetDirectoryName(Environment.ProcessPath);
        if (!string.IsNullOrEmpty(processDir)) yield return processDir;
        yield return AppContext.BaseDirectory;
    }
}
