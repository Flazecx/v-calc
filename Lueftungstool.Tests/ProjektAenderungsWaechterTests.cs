using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using Xunit;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Rückfrage bei ungespeicherten Änderungen: Vor «Neu», «Öffnen» und dem Beenden darf Arbeit
/// nie stillschweigend verloren gehen – und ohne Änderung darf nicht gefragt werden.
/// </summary>
public class ProjektAenderungsWaechterTests
{
    private sealed class Ablauf
    {
        public int Fragen;
        public int Speichern;
        public UngespeichertEntscheid Antwort = UngespeichertEntscheid.Abbrechen;
        public bool SpeichernGelingt = true;

        public bool Klaeren(ProjektAenderungsWaechter w, string stand)
            => w.DarfFortfahren(
                () => stand,
                () => { Fragen++; return Antwort; },
                () => { Speichern++; return SpeichernGelingt; });
    }

    [Fact]
    public void OhneAenderung_WirdNichtGefragt()
    {
        var w = new ProjektAenderungsWaechter();
        w.MerkeGespeichert("A");
        var a = new Ablauf();

        Assert.True(a.Klaeren(w, "A"));
        Assert.Equal(0, a.Fragen);
        Assert.Equal(0, a.Speichern);
    }

    [Fact]
    public void MitAenderung_Speichern_FaehrtErstNachDemSpeichernFort()
    {
        var w = new ProjektAenderungsWaechter();
        w.MerkeGespeichert("A");
        var a = new Ablauf { Antwort = UngespeichertEntscheid.Speichern };

        Assert.True(a.Klaeren(w, "B"));
        Assert.Equal(1, a.Fragen);
        Assert.Equal(1, a.Speichern);
    }

    /// <summary>
    /// «Speichern» gewählt, aber der Dateidialog wurde abgebrochen oder das Schreiben scheiterte:
    /// Das Projekt bleibt offen – sonst wäre die Arbeit trotz «Speichern» weg.
    /// </summary>
    [Fact]
    public void MitAenderung_SpeichernScheitert_BleibtBeimProjekt()
    {
        var w = new ProjektAenderungsWaechter();
        w.MerkeGespeichert("A");
        var a = new Ablauf { Antwort = UngespeichertEntscheid.Speichern, SpeichernGelingt = false };

        Assert.False(a.Klaeren(w, "B"));
        Assert.Equal(1, a.Speichern);
    }

    [Fact]
    public void MitAenderung_Verwerfen_FaehrtOhneSpeichernFort()
    {
        var w = new ProjektAenderungsWaechter();
        w.MerkeGespeichert("A");
        var a = new Ablauf { Antwort = UngespeichertEntscheid.Verwerfen };

        Assert.True(a.Klaeren(w, "B"));
        Assert.Equal(1, a.Fragen);
        Assert.Equal(0, a.Speichern);
    }

    [Fact]
    public void MitAenderung_Abbrechen_BleibtBeimProjekt()
    {
        var w = new ProjektAenderungsWaechter();
        w.MerkeGespeichert("A");
        var a = new Ablauf { Antwort = UngespeichertEntscheid.Abbrechen };

        Assert.False(a.Klaeren(w, "B"));
        Assert.Equal(1, a.Fragen);
        Assert.Equal(0, a.Speichern);
    }

    /// <summary>Nach dem Speichern ist der neue Stand der Vergleichsstand.</summary>
    [Fact]
    public void NachDemSpeichern_WirdNichtMehrGefragt()
    {
        var w = new ProjektAenderungsWaechter();
        w.MerkeGespeichert("A");
        Assert.True(w.HatAenderungen("B"));

        w.MerkeGespeichert("B");

        Assert.False(w.HatAenderungen("B"));
        Assert.True(w.HatAenderungen("A"));
    }

    /// <summary>
    /// Ohne Vergleichsstand – etwa nach dem Wiederherstellen einer automatischen Sicherung –
    /// liegt die Arbeit in keiner Datei des Anwenders: Es wird gefragt.
    /// </summary>
    [Fact]
    public void OhneVergleichsstand_WirdGefragt()
    {
        var frisch = new ProjektAenderungsWaechter();
        Assert.True(frisch.HatAenderungen("A"));

        var wiederhergestellt = new ProjektAenderungsWaechter();
        wiederhergestellt.MerkeGespeichert("A");
        wiederhergestellt.MerkeUngespeichert();
        var a = new Ablauf { Antwort = UngespeichertEntscheid.Abbrechen };

        Assert.False(a.Klaeren(wiederhergestellt, "A"));
        Assert.Equal(1, a.Fragen);
    }

    /// <summary>Lässt sich der Stand nicht bestimmen, wird gefragt statt stillschweigend verworfen.</summary>
    [Fact]
    public void StandNichtBestimmbar_WirdGefragt()
    {
        var w = new ProjektAenderungsWaechter();
        w.MerkeGespeichert("A");
        var fragen = 0;

        var weiter = w.DarfFortfahren(
            () => throw new InvalidOperationException("Stand nicht bestimmbar"),
            () => { fragen++; return UngespeichertEntscheid.Abbrechen; },
            () => true);

        Assert.False(weiter);
        Assert.Equal(1, fragen);
    }

    // ── Fingerabdruck des Projektinhalts ─────────────────────────────────

    [Fact]
    public void Fingerabdruck_ZeitpunktDesSpeichernsZaehltNicht()
    {
        var a = new ProjectDto { ProjektName = "Muster", SavedUtc = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        var b = new ProjectDto { ProjektName = "Muster", SavedUtc = new DateTime(2030, 6, 1, 0, 0, 0, DateTimeKind.Utc) };

        Assert.Equal(ProjectSerializer.Fingerabdruck(a), ProjectSerializer.Fingerabdruck(b));
        // Der Vergleich verändert die Daten nicht.
        Assert.Equal(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), a.SavedUtc);
    }

    [Fact]
    public void Fingerabdruck_AendertSichMitDemInhalt()
    {
        var a = new ProjectDto { ProjektName = "Muster" };
        var b = new ProjectDto { ProjektName = "Muster 2" };

        Assert.NotEqual(ProjectSerializer.Fingerabdruck(a), ProjectSerializer.Fingerabdruck(b));
    }

    /// <summary>Das Speichern selbst (setzt Zeitpunkt und Dateiversion) gilt nicht als Änderung.</summary>
    [Fact]
    public void Fingerabdruck_BleibtUeberDasSpeichernHinwegGleich()
    {
        var dto = new ProjectDto { ProjektName = "Muster" };
        var vorher = ProjectSerializer.Fingerabdruck(dto);

        var json = ProjectSerializer.ToJson(dto);

        Assert.Equal(vorher, ProjectSerializer.Fingerabdruck(dto));
        Assert.Equal(vorher, ProjectSerializer.Fingerabdruck(ProjectSerializer.FromJson(json)));
    }

    /// <summary>
    /// Eine Anlage: Zweimal hintereinander abgebildet ist der Stand gleich, eine Neuberechnung
    /// ändert ihn nicht (sonst käme die Rückfrage ohne Eingabe), eine Eingabe ändert ihn.
    /// </summary>
    [Fact]
    public void Fingerabdruck_Anlage_NurEingabenZaehlen()
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft);
        vm.SupplyVdot_m3h = 5000;
        vm.ExtractVdot_m3h = 5000;
        vm.StartAussenluft = Psy.StateFromTRh(-8, 80, 400);
        vm.StartAbluft = Psy.StateFromTRh(22, 40, 400);
        vm.Recalculate();

        var stand = ProjectSerializer.Fingerabdruck(vm.ToProjectDto());

        Assert.Equal(stand, ProjectSerializer.Fingerabdruck(vm.ToProjectDto()));

        vm.Recalculate();
        Assert.Equal(stand, ProjectSerializer.Fingerabdruck(vm.ToProjectDto()));

        vm.SupplyVdot_m3h = 6000;
        vm.Recalculate();
        Assert.NotEqual(stand, ProjectSerializer.Fingerabdruck(vm.ToProjectDto()));
    }
}
