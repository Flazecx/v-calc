using System;
using System.Collections.Generic;
using System.IO;
using Lueftungstool.Wpf.Persistence;

namespace Lueftungstool.Tests;

/// <summary>
/// Roundtrip-Tests für das im Projekt gespeicherte Änderungsprotokoll (Issue #432):
/// Einträge überleben Save→Load, und ältere Projektdateien ohne <c>ChangeLog</c>
/// laden fehlerfrei (null).
/// </summary>
public class ProjectChangeLogRoundtripTests
{
    [Fact]
    public void Roundtrip_PreservesChangeLogEntries()
    {
        var ts = new DateTime(2026, 7, 9, 10, 30, 0);
        var dto = new ProjectDto
        {
            ChangeLog = new List<ChangeLogEntryDto>
            {
                new() { User = "Anna",  Timestamp = ts, Tab = "Projektdaten",   Subject = "Projektname",       OldValue = "Alt", NewValue = "Neu" },
                new() { User = "Bruno", Timestamp = ts, Tab = "Wartungsdokument", Subject = "Wartungsintervall", OldValue = "Jährlich", NewValue = "Halbjährlich" },
            }
        };

        var path = Path.Combine(Path.GetTempPath(), $"vcalc_changelog_{Guid.NewGuid():N}.vcalc");
        try
        {
            ProjectSerializer.Save(path, dto);
            var loaded = ProjectSerializer.Load(path);

            Assert.NotNull(loaded.ChangeLog);
            Assert.Equal(2, loaded.ChangeLog!.Count);

            var first = loaded.ChangeLog[0];
            Assert.Equal("Anna", first.User);
            Assert.Equal(ts, first.Timestamp);
            Assert.Equal("Projektdaten", first.Tab);
            Assert.Equal("Projektname", first.Subject);
            Assert.Equal("Alt", first.OldValue);
            Assert.Equal("Neu", first.NewValue);

            Assert.Equal("Halbjährlich", loaded.ChangeLog[1].NewValue);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Load_FileWithoutChangeLog_ChangeLogIsNull_AndDoesNotThrow()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vcalc_legacy_{Guid.NewGuid():N}.vcalc");
        try
        {
            // Minimales „altes" Projektfile ohne changeLog-Feld.
            File.WriteAllText(path, "{\"fileType\":\"Project\",\"version\":1}");

            var loaded = ProjectSerializer.Load(path);

            Assert.Null(loaded.ChangeLog);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
