using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Crash-Diagnostik: schreibt bei unbehandelten Exceptions einen Windows-Minidump
/// (dbghelp.dll / MiniDumpWriteDump) plus einen lesbaren Textreport nach
/// %LOCALAPPDATA%\v-calc\crashdumps. Es werden maximal <see cref="MaxDumpsToKeep"/>
/// Crashes aufbewahrt (ältere werden gelöscht).
///
/// Datenschutz: Dumps enthalten Speicherinhalte des Prozesses und verlassen den
/// Rechner nie automatisch — sie dienen ausschliesslich der manuellen Analyse,
/// wenn ein Kunde sie auf Nachfrage teilt. (Opt-in-Fehlerreporting an einen
/// Server ist bewusst nicht Teil dieser Klasse.)
/// </summary>
public static class CrashDumpWriter
{
    private const int MaxDumpsToKeep = 5;

    // ── Test seam (Lueftungstool.Tests) ──────────────────────────────────────
    /// <summary>Verzeichnis-Override für Tests. Null im Produktivbetrieb.</summary>
    internal static string? DumpDirectoryOverride;

    public static string DumpDirectory => DumpDirectoryOverride ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "v-calc", "crashdumps");

    /// <summary>
    /// Schreibt Minidump + Textreport für den aktuellen Prozesszustand.
    /// Wirft niemals — wird ausschliesslich im Crash-Pfad aufgerufen.
    /// Muss auf dem Thread laufen, der die Exception behandelt, damit
    /// Marshal.GetExceptionPointers() den nativen Exception-Kontext liefert.
    /// </summary>
    public static void TryWriteDump(Exception? exception)
    {
        try
        {
            Directory.CreateDirectory(DumpDirectory);
            var baseName = $"v-calc-crash-{DateTime.Now:yyyyMMdd-HHmmss}";

            TryWriteExceptionReport(Path.Combine(DumpDirectory, baseName + ".txt"), exception);
            TryWriteMiniDump(Path.Combine(DumpDirectory, baseName + ".dmp"));
            PruneOldDumps();
        }
        catch
        {
            // Crash-Pfad: Diagnose darf den Absturz nie verschlimmern.
        }
    }

    internal static void TryWriteExceptionReport(string path, Exception? exception)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"v-calc Crash-Report  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Version:  {typeof(CrashDumpWriter).Assembly.GetName().Version}");
            sb.AppendLine($"OS:       {Environment.OSVersion} ({(Environment.Is64BitProcess ? "x64" : "x86")})");
            sb.AppendLine($".NET:     {Environment.Version}");
            sb.AppendLine($"Laufzeit: {(DateTime.Now - Process.GetCurrentProcess().StartTime):hh\\:mm\\:ss}");
            sb.AppendLine();
            sb.AppendLine(exception?.ToString() ?? "(keine Exception übergeben)");

            File.WriteAllText(path, sb.ToString());
        }
        catch
        {
            // best effort
        }
    }

    private static void TryWriteMiniDump(string path)
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

            // Flag-Kombination für aussagekräftige Managed-Dumps (Heap für SOS/ClrMD),
            // ohne MiniDumpWithFullMemory (das wären Hunderte MB):
            const uint dumpType =
                0x00000001 |  // MiniDumpWithDataSegs
                0x00000004 |  // MiniDumpWithHandleData
                0x00000020 |  // MiniDumpWithUnloadedModules
                0x00000200 |  // MiniDumpWithPrivateReadWriteMemory
                0x00000800 |  // MiniDumpWithFullMemoryInfo
                0x00001000;   // MiniDumpWithThreadInfo

            var exceptionPointers = Marshal.GetExceptionPointers();
            bool ok;

            if (exceptionPointers != IntPtr.Zero)
            {
                var info = new MinidumpExceptionInformation
                {
                    ThreadId = GetCurrentThreadId(),
                    ExceptionPointers = exceptionPointers,
                    ClientPointers = 0
                };
                ok = MiniDumpWriteDump(process.Handle, (uint)process.Id, fs.SafeFileHandle,
                    dumpType, ref info, IntPtr.Zero, IntPtr.Zero);
            }
            else
            {
                ok = MiniDumpWriteDump(process.Handle, (uint)process.Id, fs.SafeFileHandle,
                    dumpType, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            }

            if (!ok)
            {
                fs.Close();
                File.Delete(path); // unbrauchbare 0-Byte-Datei nicht liegen lassen
            }
        }
        catch
        {
            // best effort
        }
    }

    /// <summary>
    /// Behält die neuesten <see cref="MaxDumpsToKeep"/> Crashes (je .dmp + .txt),
    /// löscht ältere. Der Zeitstempel steckt im Dateinamen, daher reicht
    /// absteigende Namenssortierung.
    /// </summary>
    internal static void PruneOldDumps()
    {
        try
        {
            var dir = DumpDirectory;
            if (!Directory.Exists(dir)) return;

            var stale = Directory.GetFiles(dir, "v-calc-crash-*")
                .GroupBy(f => Path.GetFileNameWithoutExtension(f), StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .Skip(MaxDumpsToKeep)
                .SelectMany(g => g);

            foreach (var file in stale)
            {
                try { File.Delete(file); }
                catch { /* gesperrte Einzeldatei ignorieren */ }
            }
        }
        catch
        {
            // best effort
        }
    }

    // ── P/Invoke ─────────────────────────────────────────────────────────────

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct MinidumpExceptionInformation
    {
        public uint ThreadId;
        public IntPtr ExceptionPointers;
        public int ClientPointers; // BOOL
    }

    [DllImport("dbghelp.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MiniDumpWriteDump(
        IntPtr hProcess, uint processId, SafeFileHandle hFile, uint dumpType,
        ref MinidumpExceptionInformation exceptionParam, IntPtr userStreamParam, IntPtr callbackParam);

    [DllImport("dbghelp.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MiniDumpWriteDump(
        IntPtr hProcess, uint processId, SafeFileHandle hFile, uint dumpType,
        IntPtr exceptionParam, IntPtr userStreamParam, IntPtr callbackParam);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetCurrentThreadId();
}
