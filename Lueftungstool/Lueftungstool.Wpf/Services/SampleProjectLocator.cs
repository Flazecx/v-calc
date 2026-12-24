using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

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
    /// Fingerabdrücke der früher mitgelieferten Fassungen (SHA-256 des Textes ohne CR). Eine
    /// Arbeitskopie mit einem dieser Inhalte hat der Anwender nie geändert.
    /// Beim Ersetzen eines Beispiels den Fingerabdruck der bisherigen Fassung hier ergänzen.
    /// </summary>
    private static readonly HashSet<string> FruehereFassungen = new(StringComparer.OrdinalIgnoreCase)
    {
        "07cddf3a08f87ebc14ee3e38f293f624e0984cfdb3d0a1942026cf3831297ed0",
        "d92b173ccf8c96c550e771f957996d94fbc1c7379b0565c3995e4344faf9844f",
        "ac84e2eda31fbcdee2193ae4e00480441b2f3cc4759c6ef149141e459be1e2a8",
        "852f121d992c4546114342ffec44fee9e9b0ae1199a0c183bcd5fa52767451af",
    };

    /// <summary>
    /// Kopiert das Beispiel in einen beschreibbaren Benutzerordner und liefert
    /// den Pfad der Arbeitskopie. Eine Kopie, in der der Benutzer gearbeitet hat, wird
    /// nie überschrieben, sondern direkt geöffnet; eine unveränderte Kopie einer früheren
    /// Fassung wird durch die aktuelle ersetzt.
    /// </summary>
    public static string PrepareWorkingCopy(SampleProject sample)
        => PrepareWorkingCopy(sample, OrdnerDerArbeitskopien);

    private static string OrdnerDerArbeitskopien => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "v-calc", "Beispiele");

    /// <summary>
    /// Bringt eine nie geänderte Arbeitskopie auf die aktuelle Fassung, wenn sie als gewöhnliches
    /// Projekt geöffnet wird («Zuletzt geöffnet», «Projekt öffnen…», Doppelklick). Jede andere
    /// Datei bleibt unberührt.
    /// </summary>
    public static void AktualisiereArbeitskopie(string projektPfad)
        => AktualisiereArbeitskopie(projektPfad, FindSamples(), OrdnerDerArbeitskopien);

    internal static void AktualisiereArbeitskopie(
        string projektPfad, IReadOnlyList<SampleProject> samples, string ordner,
        IReadOnlySet<string>? fruehereFassungen = null)
    {
        var pfad = Path.GetFullPath(projektPfad);
        var sample = samples.FirstOrDefault(s => string.Equals(
            Path.GetFullPath(Path.Combine(ordner, Path.GetFileName(s.Path))), pfad,
            StringComparison.OrdinalIgnoreCase));

        if (sample is not null && IstUnveraendert(pfad, fruehereFassungen ?? FruehereFassungen))
            ErsetzeWennMoeglich(sample.Path, pfad);
    }

    internal static string PrepareWorkingCopy(
        SampleProject sample, string targetDir, IReadOnlySet<string>? fruehereFassungen = null)
    {
        Directory.CreateDirectory(targetDir);

        var target = Path.Combine(targetDir, Path.GetFileName(sample.Path));
        if (!File.Exists(target))
            File.Copy(sample.Path, target);
        else if (IstUnveraendert(target, fruehereFassungen ?? FruehereFassungen))
            ErsetzeWennMoeglich(sample.Path, target);
        return target;
    }

    /// <summary>Fingerabdruck einer Beispieldatei, unabhängig von der Art der Zeilenenden.</summary>
    internal static string Fingerabdruck(string pfad)
        => Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(File.ReadAllText(pfad).Replace("\r", ""))));

    private static bool IstUnveraendert(string pfad, IReadOnlySet<string> fassungen)
    {
        try { return fassungen.Contains(Fingerabdruck(pfad)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static void ErsetzeWennMoeglich(string quelle, string ziel)
    {
        // Ist die Kopie gerade geöffnet oder schreibgeschützt, bleibt es bei der bisherigen Fassung.
        try { File.Copy(quelle, ziel, overwrite: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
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
