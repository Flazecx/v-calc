using System.IO;
using System.Linq;
using Lueftungstool.Core.Loads;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Raumwerte überleben Speichern und Öffnen. Früher las das Öffnen Schallanforderung, innere
/// Lasten, Personenwerte und ΔT aus Feldern, die das Speichern nie schrieb: Die Werte standen
/// danach auf 0, eigene Eingaben waren verloren und der Volumenstrom des Raums änderte sich.
/// </summary>
public class RaumSpeichernLadenTests
{
    private static RoomRowViewModel Buero()
    {
        var r = new RoomRowViewModel
        {
            Raumnummer = "1.04",
            Name = "Büro Nord",
            Nutzung = "Büro",
            Geschoss = "1. OG",
            Bereich = "Verwaltung",
            Area_m2 = 25,
            Persons = 2,
            RoomVolume_m3 = 70,
            SizingMethod = AirflowSizingMethod.Manuell,
        };
        // Wie aus der Nutzungsbibliothek übernommen (keine eigenen Werte) …
        r.ApplyStammdaten(30, 4, 35, 5, 2, 87, 58, 6,
            applyPerson: true, applyArea: true, applyLH: true, applyPhiInt: true, applyGInt: true,
            applyPhiP: true, applyGP: true, applyDeltaT: true);
        return r;
    }

    /// <summary>Über die Projektdatei: Raum → Datei → Raum.</summary>
    private static RoomRowViewModel UeberDieDatei(RoomRowViewModel raum)
    {
        var projekt = new ProjectDto { FileType = "Project", Version = 1 };
        projekt.Rooms.Add(raum.ToDto());

        var datei = Path.Combine(Path.GetTempPath(), $"raum_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(datei, projekt);
            var geladen = ProjectSerializer.Load(datei);

            var neu = new RoomRowViewModel();
            neu.ApplyDto(geladen.Rooms.Single());
            neu.TransferAirflow_m3h = geladen.Rooms.Single().TransferAirflow_m3h;
            neu.TransferTargetRoomId = geladen.Rooms.Single().TransferTargetRoomId;
            return neu;
        }
        finally
        {
            if (File.Exists(datei)) File.Delete(datei);
        }
    }

    // ── Werte aus der Bibliothek bleiben erhalten ───────────────────────────

    [Fact]
    public void LibraryValues_SurviveSaveAndOpen()
    {
        var vorher = Buero();

        var nachher = UeberDieDatei(vorher);

        Assert.Equal(35, nachher.LH_dBA);
        Assert.Equal(5, nachher.PhiInt_Wm2);
        Assert.Equal(2, nachher.GInt_ghm2);
        Assert.Equal(87, nachher.PhiP_Wp);
        Assert.Equal(58, nachher.GP_ghp);
        Assert.Equal(6, nachher.DeltaT_SupIda_K);
        Assert.Equal(30, nachher.VdotPerPerson_m3h);
        Assert.Equal(4, nachher.VdotPerArea_m3h);
    }

    [Fact]
    public void LibraryValues_AreNotMarkedAsOwnValues_AfterOpening()
    {
        var nachher = UeberDieDatei(Buero());

        Assert.False(nachher.OverrideLH);
        Assert.False(nachher.OverridePhiInt);
        Assert.False(nachher.OverrideGInt);
        Assert.False(nachher.OverridePhiP);
        Assert.False(nachher.OverrideGP);
        Assert.False(nachher.OverrideDeltaT);       // früher nach jedem Öffnen «eigener Wert»
        Assert.False(nachher.OverrideVdotPerPerson);
        Assert.False(nachher.OverrideVdotPerArea);
    }

    [Fact]
    public void RoomAirflow_IsTheSame_AfterSaveAndOpen()
    {
        var vorher = Buero();
        Assert.True(vorher.Qv_m3h > 0);

        var nachher = UeberDieDatei(vorher);

        Assert.Equal(vorher.Qv_m3h, nachher.Qv_m3h, 6);
        Assert.Equal(vorher.PhiTot_W, nachher.PhiTot_W, 6);
        Assert.Equal(vorher.gTot_gh, nachher.gTot_gh, 6);
    }

    // ── Eigene Werte bleiben eigene Werte ──────────────────────────────────

    [Fact]
    public void OwnValues_SurviveSaveAndOpen_WithTheirMarks()
    {
        var vorher = Buero();
        vorher.LH_dBA = 30;                // Eingabe des Anwenders → eigener Wert
        vorher.PhiInt_Wm2 = 12;
        vorher.DeltaT_SupIda_K = 8;

        var nachher = UeberDieDatei(vorher);

        Assert.Equal(30, nachher.LH_dBA);
        Assert.Equal(12, nachher.PhiInt_Wm2);
        Assert.Equal(8, nachher.DeltaT_SupIda_K);
        Assert.True(nachher.OverrideLH);
        Assert.True(nachher.OverridePhiInt);
        Assert.True(nachher.OverrideDeltaT);
        Assert.False(nachher.OverrideGInt);         // nicht angefasst → bleibt Bibliothekswert
        Assert.False(nachher.OverridePhiP);
    }

    [Fact]
    public void AllStoredInputs_SurviveSaveAndOpen()
    {
        var vorher = Buero();
        vorher.SizingMethod = AirflowSizingMethod.Stufe;
        vorher.AirQualityCategory = RoomAirQualityCategory.Category3;
        vorher.VentilationEffectiveness = 0.8;
        vorher.OutdoorAirFraction = 0.9;
        vorher.DeltaX_gkg = 1.5;
        vorher.Ach_1h = 2;
        vorher.PersonenAktivitaet = "Sitzend, leichte Arbeit";
        vorher.Notiz = "Randzone";
        vorher.TransferAirflow_m3h = 60;
        vorher.TransferTargetRoomId = "ziel";
        vorher.PressureOffsetAirflow_m3h = -40;

        var nachher = UeberDieDatei(vorher);

        Assert.Equal(vorher.RoomId, nachher.RoomId);
        Assert.Equal("1.04", nachher.Raumnummer);
        Assert.Equal("Büro Nord", nachher.Name);
        Assert.Equal("Büro", nachher.Nutzung);
        Assert.Equal("1. OG", nachher.Geschoss);
        Assert.Equal("Verwaltung", nachher.Bereich);
        Assert.Equal(25, nachher.Area_m2);
        Assert.Equal(2, nachher.Persons);
        Assert.Equal(70, nachher.RoomVolume_m3);
        Assert.Equal(2, nachher.Ach_1h);
        Assert.Equal(AirflowSizingMethod.Stufe, nachher.SizingMethod);
        Assert.Equal(RoomAirQualityCategory.Category3, nachher.AirQualityCategory);
        Assert.Equal(0.8, nachher.VentilationEffectiveness);
        Assert.Equal(0.9, nachher.OutdoorAirFraction);
        Assert.Equal(1.5, nachher.DeltaX_gkg);
        Assert.Equal("Sitzend, leichte Arbeit", nachher.PersonenAktivitaet);
        Assert.Equal("Randzone", nachher.Notiz);
        Assert.Equal(60, nachher.TransferAirflow_m3h);
        Assert.Equal("ziel", nachher.TransferTargetRoomId);
        Assert.Equal(-40, nachher.PressureOffsetAirflow_m3h);      // früher gar nicht gespeichert
    }

    [Fact]
    public void ZeroValues_StayZero_AndAreNotReplacedByOldFields()
    {
        // Alles bewusst auf 0 gesetzt: Der Wertestand sagt, dass die heutigen Felder gelten –
        // sonst würde ΔT aus dem früheren Feld (Startwert 6 K) zurückkehren.
        var vorher = Buero();
        vorher.LH_dBA = 0;
        vorher.PhiInt_Wm2 = 0;
        vorher.GInt_ghm2 = 0;
        vorher.PhiP_Wp = 0;
        vorher.GP_ghp = 0;
        vorher.DeltaT_SupIda_K = 0;

        var nachher = UeberDieDatei(vorher);

        Assert.Equal(0, nachher.LH_dBA);
        Assert.Equal(0, nachher.DeltaT_SupIda_K);
        Assert.True(nachher.OverrideDeltaT);
    }

    // ── Ältere Dateien ─────────────────────────────────────────────────

    [Fact]
    public void OlderFile_WithTheFormerFields_IsStillConverted()
    {
        // So ist das mitgelieferte Beispielprojekt aufgebaut: frühere Felder, heutige leer.
        var alt = new RoomDto
        {
            RoomId = "alt",
            Name = "Sitzungszimmer",
            Nutzung = "Sitzungszimmer",
            Area_m2 = 30,
            Persons = 8,
            LAsoll_dBA = 35,
            QintSens_Wm2 = 10,
            QintLat_Wm2 = 2,
            QpersSens_Wp = 70,
            QpersLat_Wp = 45,
            OverrideQintSens = true,
            DeltaT_K = 8,
        };

        var raum = new RoomRowViewModel();
        raum.ApplyDto(alt);

        Assert.Equal(35, raum.LH_dBA);
        Assert.Equal(10, raum.PhiInt_Wm2);
        Assert.Equal(70, raum.PhiP_Wp);
        Assert.Equal(2 * 1.44, raum.GInt_ghm2, 9);          // W → g/h wie bisher
        Assert.Equal(45 * 1.44, raum.GP_ghp, 9);
        Assert.Equal(8, raum.DeltaT_SupIda_K);
        Assert.True(raum.OverridePhiInt);
        Assert.True(raum.OverrideDeltaT);                   // ältere Dateien: ΔT gilt als eigener Wert
    }

    [Fact]
    public void FileOfAnEarlierVersion_WithTodaysFieldsButNoMarker_IsRecognised()
    {
        // Von einer früheren Programmversion gespeichert: heutige Felder vorhanden, Wertestand
        // fehlt. Die Werte stehen in der Datei und werden jetzt wieder gelesen.
        var dto = Buero().ToDto();
        dto.Wertestand = 0;
        dto.DeltaT_K = 6;

        var raum = new RoomRowViewModel();
        raum.ApplyDto(dto);

        Assert.Equal(35, raum.LH_dBA);
        Assert.Equal(5, raum.PhiInt_Wm2);
        Assert.Equal(87, raum.PhiP_Wp);
        Assert.False(raum.OverrideDeltaT);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Marker_Decides_WhenAllValuesAreZero(int wertestand, bool heutigeWerte)
        => Assert.Equal(heutigeWerte, RoomRowViewModel.HatHeutigeWerte(new RoomDto { Wertestand = wertestand }));

    [Fact]
    public void EveryInputOfARoom_IsWrittenToTheFile()
    {
        // Wächter: Kommt eine neue Eingabe am Raum dazu, muss sie auch gespeichert werden.
        // Bewusst ausgenommen: der Auswahlhaken, die Luftdichte (kommt aus der Anlagenhöhe) und
        // die einströmende Überströmluft (ergibt sich aus den Angaben der anderen Räume) sowie die
        // beiden Spalten-Ansichten der Luftraten (sie schreiben in VdotPerArea_m3h / VdotPerPerson_m3h).
        var ausgenommen = new[]
        {
            "IsChecked", "AirDensity_kgm3", "AvailableRoomIds",
            "IncomingTransferAir_m3h", "IncomingTransferSources",
            "RateJeFlaecheAnzeige", "RateJePersonAnzeige",
            "AussenluftanteilProzent",        // Prozent-Ansicht von OutdoorAirFraction
        };

        var eingaben = typeof(RoomRowViewModel).GetProperties()
            .Where(p => p.CanRead && p.SetMethod is { IsPublic: true })
            .Select(p => p.Name)
            .Where(n => !ausgenommen.Contains(n))
            .ToList();

        var gespeichert = typeof(RoomDto).GetProperties().Select(p => p.Name).ToHashSet();

        var fehlend = eingaben.Where(n => !gespeichert.Contains(n)).ToList();
        Assert.True(fehlend.Count == 0, "Nicht gespeicherte Raum-Eingaben: " + string.Join(", ", fehlend));
    }
}
