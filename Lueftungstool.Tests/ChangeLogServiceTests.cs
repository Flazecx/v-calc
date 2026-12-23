using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für das Änderungsprotokoll (<see cref="ChangeLogService"/>, Issue #432):
/// Stempeln von Benutzer/Tab, Begrenzung auf 200, Unterdrückung, Coalescing, Leeren.
/// </summary>
public class ChangeLogServiceTests
{
    private static ChangeLogService CreateService(string user = "Max", string tab = "Projektdaten")
    {
        var svc = new ChangeLogService
        {
            CurrentUserProvider = () => user,
            CurrentTabProvider  = () => tab,
        };
        return svc;
    }

    [Fact]
    public void MaxEntries_IsExactly200()
    {
        Assert.Equal(200, ChangeLogService.MaxEntries);
    }

    [Fact]
    public void Record_StampsUserAndTabFromProviders()
    {
        var svc = CreateService(user: "Anna", tab: "Komponenten");

        svc.Record("Projektname", "", "Neu");

        var e = Assert.Single(svc.Entries);
        Assert.Equal("Anna", e.User);
        Assert.Equal("Komponenten", e.Tab);
        Assert.Equal("Projektname", e.Subject);
        Assert.Equal("Neu", e.NewValue);
    }

    [Fact]
    public void Record_ExplicitTab_OverridesProvider()
    {
        var svc = CreateService(tab: "Projektdaten");

        svc.Record("Wartungsintervall", "Jährlich", "Halbjährlich", tab: "Wartungsdokument");

        Assert.Equal("Wartungsdokument", svc.Entries[0].Tab);
    }

    [Fact]
    public void Record_IgnoresEmptySubject()
    {
        var svc = CreateService();

        svc.Record("   ", "a", "b");

        Assert.Empty(svc.Entries);
    }

    [Fact]
    public void Record_NewestEntryIsFirst()
    {
        var svc = CreateService();

        svc.Record("A", "", "1");
        svc.Record("B", "", "2");

        Assert.Equal("B", svc.Entries[0].Subject);
        Assert.Equal("A", svc.Entries[1].Subject);
    }

    [Fact]
    public void Record_TrimsToMaxEntries()
    {
        var svc = CreateService();

        for (int i = 0; i < 250; i++)
            svc.Record($"Feld{i}", "", i.ToString());

        Assert.Equal(ChangeLogService.MaxEntries, svc.Entries.Count);
        Assert.Equal("Feld249", svc.Entries[0].Subject);   // neuester
        Assert.Equal("Feld50", svc.Entries[^1].Subject);    // ältester überlebender
    }

    [Fact]
    public void Suppress_DiscardsRecords()
    {
        var svc = CreateService();

        svc.BeginSuppress();
        svc.Record("A", "", "1");
        Assert.Empty(svc.Entries);

        svc.EndSuppress();
        svc.Record("B", "", "2");
        Assert.Single(svc.Entries);
    }

    [Fact]
    public void Suppress_IsNested()
    {
        var svc = CreateService();

        svc.BeginSuppress();
        svc.BeginSuppress();
        svc.EndSuppress();
        svc.Record("A", "", "1");   // äußerer Scope noch aktiv

        Assert.Empty(svc.Entries);

        svc.EndSuppress();
        svc.Record("B", "", "2");
        Assert.Single(svc.Entries);
    }

    [Fact]
    public void Coalesce_SameFieldRapid_MergesToOne_PreservingOriginalOldValue()
    {
        var svc = CreateService();

        svc.Record("Projektname", "Alt", "A");
        svc.Record("Projektname", "A", "AB");
        svc.Record("Projektname", "AB", "ABC");

        var e = Assert.Single(svc.Entries);
        Assert.Equal("Alt", e.OldValue);   // Ursprungswert bleibt
        Assert.Equal("ABC", e.NewValue);   // Endwert aktualisiert
    }

    [Fact]
    public void Coalesce_ZurueckAufUrsprungswert_EntferntDenEintrag()
    {
        var svc = CreateService();

        svc.Record("Projektname", "Alt", "Neu");
        svc.Record("Projektname", "Neu", "Alt");

        // Ändern und zurückstellen ist unter dem Strich keine Änderung.
        Assert.Empty(svc.Entries);
    }

    [Fact]
    public void Coalesce_ZurueckAufUrsprungswert_LaesstAeltereEintraegeStehen()
    {
        var svc = CreateService();

        svc.Record("Standort", "", "Zürich");
        svc.Record("Projektname", "Alt", "Neu");
        svc.Record("Projektname", "Neu", "Alt");

        var e = Assert.Single(svc.Entries);
        Assert.Equal("Standort", e.Subject);
    }

    [Theory]
    [InlineData("5", "5")]
    [InlineData(" 5 ", "5")]
    [InlineData(null, "")]
    [InlineData(null, null)]
    public void Record_GleicherAltUndNeuwert_WirdNichtProtokolliert(string? alt, string? neu)
    {
        var svc = CreateService();

        svc.Record("Volumenstrom", alt, neu);

        Assert.Empty(svc.Entries);
    }

    [Fact]
    public void Coalesce_DifferentSubject_DoesNotMerge()
    {
        var svc = CreateService();

        svc.Record("Projektname", "", "A");
        svc.Record("Standort", "", "Zürich");

        Assert.Equal(2, svc.Entries.Count);
    }

    [Fact]
    public void Clear_RemovesAllEntries()
    {
        var svc = CreateService();
        svc.Record("A", "", "1");
        svc.Record("B", "", "2");

        svc.Clear();

        Assert.Empty(svc.Entries);
    }

    [Fact]
    public void AddLoaded_PreservesOrderAndTrims()
    {
        var svc = CreateService();

        for (int i = 0; i < 210; i++)
            svc.AddLoaded(new Wpf.Models.ChangeLogEntry { Subject = $"L{i}" });

        Assert.Equal(ChangeLogService.MaxEntries, svc.Entries.Count);
        Assert.Equal("L0", svc.Entries[0].Subject);   // AddLoaded hängt hinten an → Reihenfolge erhalten
    }

    [Fact]
    public void Entry_DisplayValues_ShowDashForEmpty()
    {
        var svc = CreateService();
        svc.Record("Komponente X", null, "hinzugefügt");

        Assert.Equal("—", svc.Entries[0].OldValueDisplay);
        Assert.Equal("hinzugefügt", svc.Entries[0].NewValueDisplay);
    }
}
