using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.Persistence;

/// <summary>
/// Provides atomic file write operations using a write-to-temp-then-replace pattern,
/// so that the destination file is never left in a partially written state if the
/// application crashes or loses power during a save operation.
/// </summary>
public static class AtomicFile
{
    /// <summary>
    /// Writes <paramref name="text"/> to <paramref name="path"/> atomically.
    /// A backup of the previous file is kept at <c><paramref name="path"/>.bak</c>.
    /// </summary>
    public static void WriteAllText(string path, string text, Encoding? encoding = null)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tmpPath = path + ".tmp";
        try
        {
            if (encoding is null)
                File.WriteAllText(tmpPath, text);
            else
                File.WriteAllText(tmpPath, text, encoding);

            ReplaceOrMove(tmpPath, path);
        }
        catch
        {
            TryDelete(tmpPath);
            throw;
        }
    }

    /// <summary>
    /// Writes <paramref name="text"/> to <paramref name="path"/> atomically and asynchronously.
    /// A backup of the previous file is kept at <c><paramref name="path"/>.bak</c>.
    /// </summary>
    public static async Task WriteAllTextAsync(string path, string text, Encoding? encoding = null, CancellationToken cancellationToken = default)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tmpPath = path + ".tmp";
        try
        {
            if (encoding is null)
                await File.WriteAllTextAsync(tmpPath, text, cancellationToken);
            else
                await File.WriteAllTextAsync(tmpPath, text, encoding, cancellationToken);

            ReplaceOrMove(tmpPath, path);
        }
        catch
        {
            TryDelete(tmpPath);
            throw;
        }
    }

    private static void ReplaceOrMove(string tmpPath, string destPath)
    {
        if (File.Exists(destPath))
        {
            var bakPath = destPath + ".bak";
            File.Replace(tmpPath, destPath, bakPath);
        }
        else
        {
            File.Move(tmpPath, destPath, overwrite: true);
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { /* best effort – ignore errors when cleaning up temp file */ }
    }
}
