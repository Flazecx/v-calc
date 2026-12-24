using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using System.IO;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Beispielprojekte in <c>Lueftungstool.Wpf/Distribution/Beispiele</c>:
/// der Generator (env-gated) erzeugt sie über die echten ViewModels/Serializer,
/// der Lade-Test sichert dauerhaft ab, dass die eingecheckten Dateien mit dem
/// aktuellen Schema ladbar bleiben.
///
/// Neu generieren:
///   $env:VCALC_GENERATE_SAMPLES = "1"
///   dotnet test Lueftungstool.Tests --filter FullyQualifiedName~SampleProjectTests
/// </summary>
public class SampleProjectTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Lueftungstool.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string SamplesDir()
        => Path.Combine(RepoRoot(), "Lueftungstool", "Lueftungstool.Wpf", "Distribution", "Beispiele");

    private static string SamplePath()
        => Path.Combine(SamplesDir(), "Buerogebaeude Muster.vcalc");

    // ── Generator (nur mit VCALC_GENERATE_SAMPLES=1 aktiv) ──────────────────

    [Fact]
    public void GenerateSampleProject_Buerogebaeude()
    {
        if (Environment.GetEnvironmentVariable("VCALC_GENERATE_SAMPLES") != "1")
            return;

        var dto = BuildBuerogebaeude();
        Directory.CreateDirectory(SamplesDir());
        ProjectSerializer.Save(SamplePath(), dto);

        Assert.True(File.Exists(SamplePath()));
    }

    // ── Permanenter Schutz: eingechecktes Beispiel bleibt ladbar ────────────

    [Fact]
    public void SampleProject_Buerogebaeude_LoadsAndIsPlausible()
    {
        var path = SamplePath();
        Assert.True(File.Exists(path), $"Beispielprojekt fehlt: {path}");

        var dto = ProjectSerializer.Load(path);

        Assert.Equal("Bürogebäude Muster", dto.ProjektName);
        Assert.True(dto.Rooms.Count >= 10, "Beispiel soll ein realistisches Raumbuch haben");
        Assert.Equal(2, dto.Anlagen.Count);
        Assert.All(dto.Anlagen, a =>
        {
            Assert.NotNull(a.Schema);
            Assert.True(a.Schema!.Devices.Count >= 4, $"Anlage {a.Name}: Schema ohne Geräte");
            Assert.NotEmpty(a.AssignedRoomIds);
        });

        // Jeder zugewiesene Raum muss im Raumbuch existieren.
        var roomIds = dto.Rooms.Select(r => r.RoomId).ToHashSet();
        Assert.All(dto.Anlagen.SelectMany(a => a.AssignedRoomIds),
            id => Assert.Contains(id, roomIds));

        // Schema-Roundtrip durch das ViewModel (wie beim echten Öffnen).
        foreach (var anlage in dto.Anlagen)
        {
            var vm = new SchemaViewModel();
            vm.ApplySchemaDto(anlage.Schema!, recalc: false);
            Assert.Equal(anlage.Schema!.Devices.Count, vm.Devices.Count);
        }
    }

    [Fact]
    public void SampleProject_Buerogebaeude_HatJeLuftwegEinenVentilatorAufDerRichtigenSeite()
    {
        var dto = ProjectSerializer.Load(SamplePath());

        Assert.All(dto.Anlagen, a =>
        {
            var vm = new SchemaViewModel();
            vm.ApplySchemaDto(a.Schema!, recalc: false);

            var ventilatoren = vm.Devices.Where(d => d.Typ == ApparatTyp.Ventilator).Select(d => d.Medium);
            Assert.Equal([Medium.Zuluft, Medium.Abluft], ventilatoren);

            Assert.All(vm.Devices, d => Assert.True(
                d.Medium is Medium.Aussenluft or Medium.Fortluft ? d.X + d.Width <= vm.WrgX : d.X >= vm.WrgXRight,
                $"{a.Name}: {d.Name} ({d.Medium}) steht auf der falschen Seite der Wärmerückgewinnung"));

            // Die Datei passt zum heutigen Schema, beim Laden rückt nichts.
            Assert.Equal(a.Schema!.Devices.Select(d => d.X), vm.Devices.Select(d => d.X));
        });
    }

    [Fact]
    public void Arbeitskopie_WirdNurErsetztWennSieUnveraendertIst()
    {
        var ordner = Directory.CreateTempSubdirectory("vcalc-beispiel").FullName;
        try
        {
            var alt = Path.Combine(ordner, "alt", "Beispiel.vcalc");
            var neu = Path.Combine(ordner, "neu", "Beispiel.vcalc");
            var ziel = Path.Combine(ordner, "ziel");
            Directory.CreateDirectory(Path.GetDirectoryName(alt)!);
            Directory.CreateDirectory(Path.GetDirectoryName(neu)!);
            File.WriteAllText(alt, "{\r\n  \"stand\": 1\r\n}");
            File.WriteAllText(neu, "{\r\n  \"stand\": 2\r\n}");
            var frueher = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { SampleProjectLocator.Fingerabdruck(alt) };

            // erste Kopie
            var kopie = SampleProjectLocator.PrepareWorkingCopy(new SampleProject("Beispiel", alt), ziel, frueher);
            Assert.Equal(File.ReadAllText(alt), File.ReadAllText(kopie));

            // unverändert, auch mit anderen Zeilenenden: die neue Fassung kommt an
            File.WriteAllText(kopie, File.ReadAllText(alt).Replace("\r", ""));
            SampleProjectLocator.PrepareWorkingCopy(new SampleProject("Beispiel", neu), ziel, frueher);
            Assert.Equal(File.ReadAllText(neu), File.ReadAllText(kopie));

            // vom Anwender geändert: bleibt
            File.WriteAllText(kopie, "{ \"stand\": 1, \"eigenes\": true }");
            SampleProjectLocator.PrepareWorkingCopy(new SampleProject("Beispiel", neu), ziel, frueher);
            Assert.Contains("eigenes", File.ReadAllText(kopie));
        }
        finally
        {
            Directory.Delete(ordner, recursive: true);
        }
    }

    [Fact]
    public void Arbeitskopie_WirdAuchBeimGewoehnlichenOeffnenErneuert()
    {
        var ordner = Directory.CreateTempSubdirectory("vcalc-beispiel").FullName;
        try
        {
            var quelle = Path.Combine(ordner, "neu", "Beispiel.vcalc");
            var kopien = Path.Combine(ordner, "kopien");
            var kopie = Path.Combine(kopien, "Beispiel.vcalc");
            var anderswo = Path.Combine(ordner, "Beispiel.vcalc");
            Directory.CreateDirectory(Path.GetDirectoryName(quelle)!);
            Directory.CreateDirectory(kopien);
            File.WriteAllText(quelle, "neu");
            File.WriteAllText(kopie, "alt");
            File.WriteAllText(anderswo, "alt");
            var samples = new[] { new SampleProject("Beispiel", quelle) };
            var frueher = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { SampleProjectLocator.Fingerabdruck(kopie) };

            // Gleicher Name und Inhalt, aber nicht im Ordner der Arbeitskopien: gehört dem Anwender.
            SampleProjectLocator.AktualisiereArbeitskopie(anderswo, samples, kopien, frueher);
            Assert.Equal("alt", File.ReadAllText(anderswo));

            // «Zuletzt geöffnet» öffnet die Arbeitskopie unmittelbar.
            SampleProjectLocator.AktualisiereArbeitskopie(kopie, samples, kopien, frueher);
            Assert.Equal("neu", File.ReadAllText(kopie));

            // vom Anwender geändert: bleibt
            File.WriteAllText(kopie, "eigenes");
            SampleProjectLocator.AktualisiereArbeitskopie(kopie, samples, kopien, frueher);
            Assert.Equal("eigenes", File.ReadAllText(kopie));
        }
        finally
        {
            Directory.Delete(ordner, recursive: true);
        }
    }

    [Fact]
    public void SampleProject_Buerogebaeude_NeedsNoStoredUserValues()
    {
        // Das Beispiel muss auf einem frisch installierten Rechner rechnen, auf dem noch keine
        // eigenen Vorgaben hinterlegt sind: Kein Raum bemisst nach Stufe, jeder bringt seine
        // Luftmenge selbst mit (Luftwechsel oder Luftmenge je Person bzw. Fläche).
        var dto = ProjectSerializer.Load(SamplePath());

        Assert.All(dto.Rooms, r =>
        {
            Assert.Equal(Lueftungstool.Core.Loads.AirflowSizingMethod.Manuell, r.SizingMethod);
            Assert.True(r.Ach_1h > 0 || r.VdotPerPerson_m3h > 0 || r.VdotPerArea_m3h > 0,
                $"Raum «{r.Name}» ohne Luftmenge");
        });
    }

    // ── Aufbau des Beispiels ─────────────────────────────────────────────────

    private static ProjectDto BuildBuerogebaeude()
    {
        var rooms = new List<RoomDto>();

        RoomDto Room(string name, string nutzung, string geschoss, double area, int persons,
            double laSoll = 35, double ach = 0, double jeFlaeche = 4)
        {
            var r = new RoomDto
            {
                RoomId = Guid.NewGuid().ToString("N"),
                Name = name,
                Nutzung = nutzung,
                Geschoss = geschoss,
                Bereich = geschoss == "EG" ? "Erdgeschoss" : "Obergeschoss",
                Area_m2 = area,
                Persons = persons,
                RoomVolume_m3 = Math.Round(area * (geschoss == "EG" ? 2.8 : 2.7), 1),
                Ach_1h = ach,
                LAsoll_dBA = laSoll,
                // Luftmengen stehen direkt am Raum (frei gewählte Werte für das Beispiel):
                // Räume mit Luftwechsel-Vorgabe rechnen über den Luftwechsel, die übrigen
                // über 30 m³/h je Person bzw. die Luftmenge je Fläche.
                SizingMethod = Lueftungstool.Core.Loads.AirflowSizingMethod.Manuell,
                VdotPerPerson_m3h = ach > 0 ? 0 : 30,
                VdotPerArea_m3h = ach > 0 ? 0 : jeFlaeche,
                OverrideVdotPerPerson = ach <= 0,
                OverrideVdotPerArea = ach <= 0,
                DeltaT_K = 8.0,
            };
            rooms.Add(r);
            return r;
        }

        // Erdgeschoss
        var empfang   = Room("Empfang",            "Büro",           "EG", 45, 2);
        var grossEg   = Room("Grossraumbüro EG",   "Büro",           "EG", 120, 12);
        var sitz1     = Room("Sitzungszimmer 1",   "Sitzungszimmer", "EG", 30, 8, jeFlaeche: 5);
        var cafeteria = Room("Cafeteria",          "Restaurant",     "EG", 60, 20, laSoll: 40, jeFlaeche: 5);
        var wcEg      = Room("WC EG",              "WC",             "EG", 15, 0,
                             laSoll: 40, ach: 8);
        var korridorEg = Room("Korridor EG",       "Verkehrsfläche", "EG", 40, 0,
                             laSoll: 40, ach: 1);

        // Obergeschoss
        var grossOg   = Room("Grossraumbüro OG",   "Büro",           "1.OG", 140, 14);
        var bueroGl   = Room("Büro Geschäftsleitung", "Büro",        "1.OG", 25, 2, laSoll: 30);
        var sitz2     = Room("Sitzungszimmer 2",   "Sitzungszimmer", "1.OG", 35, 10, jeFlaeche: 5);
        var wcOg      = Room("WC OG",              "WC",             "1.OG", 15, 0,
                             laSoll: 40, ach: 8);
        var korridorOg = Room("Korridor OG",       "Verkehrsfläche", "1.OG", 40, 0,
                             laSoll: 40, ach: 1);

        // Anlage 1: Büroflächen – Heizen und Kühlen, Luftmenge nach CO2
        var schemaBuero = BuildSchema(kuehlen: true, co2: true);
        // Anlage 2: Gastro/Nebenräume (Cafeteria, WCs, Korridore) – nur Heizen
        var schemaNeben = BuildSchema(kuehlen: false, co2: false);

        return new ProjectDto
        {
            FileType = "Project",
            Version = 1,
            ProjektName = "Bürogebäude Muster",
            Plz = "8000",
            AnlagenStandort = "Zürich",
            KlimaStation = "Zürich-Kloten",
            Sachbearbeiter = "Beispiel",
            AnlagenHoehe_m_text = "430",
            Volumenstrom_m3h_text = "4500",
            Geschosse = new List<GeschossHoeheDto>
            {
                new() { Geschoss = "EG",   LichteHoehe_m_text = "2.80" },
                new() { Geschoss = "1.OG", LichteHoehe_m_text = "2.70" },
            },
            AulSommer = new AirPointDto { TC = "32",  RhPercent = "40" },
            AblSommer = new AirPointDto { TC = "26",  RhPercent = "50" },
            AulWinter = new AirPointDto { TC = "-8",  RhPercent = "90" },
            AblWinter = new AirPointDto { TC = "22",  RhPercent = "30" },
            Rooms = rooms,
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    AnlageId = Guid.NewGuid().ToString("N"),
                    Name = "Anlage 01 Büro",
                    Schema = schemaBuero,
                    AnlageInfo = new AnlageInfoDto
                    {
                        AnlagenNummer = "L01",
                        AnlagenBezeichnung = "Monoblock Büroflächen",
                        GebaeudeBereich = "Büro EG + OG",
                    },
                    AssignedRoomIds = new List<string>
                    {
                        empfang.RoomId!, grossEg.RoomId!, sitz1.RoomId!,
                        grossOg.RoomId!, bueroGl.RoomId!, sitz2.RoomId!,
                    },
                },
                new()
                {
                    AnlageId = Guid.NewGuid().ToString("N"),
                    Name = "Anlage 02 Gastro/Nebenräume",
                    Schema = schemaNeben,
                    AnlageInfo = new AnlageInfoDto
                    {
                        AnlagenNummer = "L02",
                        AnlagenBezeichnung = "Monoblock Cafeteria und Nebenräume",
                        GebaeudeBereich = "EG + OG Nebenflächen",
                    },
                    AssignedRoomIds = new List<string>
                    {
                        cafeteria.RoomId!, wcEg.RoomId!, korridorEg.RoomId!,
                        wcOg.RoomId!, korridorOg.RoomId!,
                    },
                },
            },
        };
    }

    /// <summary>
    /// Baut das Anlagen-Schema über den Schnellstart-Assistenten des echten SchemaViewModel, damit
    /// Kette, Positionen und Parameter exakt dem entsprechen, was die App selbst erzeugt: je ein
    /// Ventilator in Zu- und Abluft, Register in der Zuluft,
    /// Schalldämpfer zu den Räumen und nach aussen.
    /// </summary>
    private static SchemaDto BuildSchema(bool kuehlen, bool co2)
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Plattentauscher,
            Heizen = true,
            Kuehlen = kuehlen,
            Frostschutz = true,
            ReplaceExisting = true,
        });

        // Das Gitter hat keinen Startwert für den Druckverlust, im Beispiel soll er nicht fehlen.
        foreach (var gitter in vm.Devices.Where(d => d.Typ == ApparatTyp.Wetterschutzgitter))
            gitter.Params["dp_Pa"] = "20";

        vm.UseWinter = true;
        vm.ReglBetriebsart = "Betriebsprogramm";
        vm.ReglWrgSteuerung = true;
        vm.ReglFrostschutzSteuerung = true;
        vm.ReglCo2Steuerung = co2;
        vm.ReglVav = co2;
        vm.SoundGrenzwert = 35;

        return vm.ToSchemaDto();
    }
}
