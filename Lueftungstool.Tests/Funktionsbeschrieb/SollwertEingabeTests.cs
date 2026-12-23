using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Regeltechnik;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Funktionsbeschrieb;

/// <summary>
/// Jede Zahl, die der Funktionsbeschrieb oder ein Regelkreis nennt, lässt sich eingeben, und
/// der Text folgt der Eingabe: CO₂-Schwellen, Zuluft-Sollwert ohne Register, Frostgrenzwert,
/// Schutzaktion und Freigabelogik. Beschrieben wird nur, was die Anlage hat.
/// </summary>
public class SollwertEingabeTests
{
    private static SchemaViewModel Anlage(bool wrg = true, bool erhitzer = false, bool kuehler = false)
    {
        var schema = new SchemaViewModel { WrgEnabled = wrg };
        if (erhitzer)
            schema.Devices.Add(new DeviceViewModel(901, Medium.Zuluft, "Lufterhitzer", 600, 0)
            {
                Typ = ApparatTyp.Lufterhitzer, Width = 40, Height = 40,
            });
        if (kuehler)
            schema.Devices.Add(new DeviceViewModel(902, Medium.Zuluft, "Luftkühler", 700, 0)
            {
                Typ = ApparatTyp.Luftkuehler, Width = 40, Height = 40,
            });
        schema.OnRegeltechnikStateChanged();
        return schema;
    }

    private static string? Kapitel(SchemaViewModel schema, string schluessel)
        => schema.GenerateFunktionsbeschriebBlocks().SingleOrDefault(b => b.SectionKey == schluessel)?.Content;

    private static string? KapitelInAnsicht(SchemaViewModel schema, string schluessel)
        => schema.FunctionBlocks.SingleOrDefault(b => b.SectionKey == schluessel)?.Content;

    // ── CO₂-Schwellen ────────────────────────────────────────────────────────

    [Fact]
    public void Co2Schwellen_Eingabe_StehtImFunktionsbeschrieb()
    {
        var schema = Anlage();
        schema.ReglCo2Steuerung = true;

        schema.SetpointCo2Warnung = 900;
        schema.SetpointCo2Alarm = 1300;

        var text = Kapitel(schema, "Co2Control");
        Assert.NotNull(text);
        Assert.Contains("Warnschwelle: 900 ppm", text);
        Assert.Contains("Alarmschwelle: 1300 ppm", text);
        Assert.Equal(900, schema.DerivedControlConcept.Setpoints.Co2GrenzwertWarnung);
        Assert.Equal(1300, schema.DerivedControlConcept.Setpoints.Co2GrenzwertAlarm);
    }

    [Fact]
    public void Co2Schwellen_Eingabe_AktualisiertDieAnsicht()
    {
        var schema = Anlage();
        schema.ReglCo2Steuerung = true;

        schema.SetpointCo2Warnung = 850;

        Assert.Contains("Warnschwelle: 850 ppm", KapitelInAnsicht(schema, "Co2Control"));
    }

    [Fact]
    public void Co2Schwellen_UeberlebenNeuaufbauUndSpeichern()
    {
        var schema = Anlage();
        schema.ReglCo2Steuerung = true;
        schema.SetpointCo2Warnung = 900;
        schema.SetpointCo2Alarm = 1300;

        schema.OnRegeltechnikStateChanged();
        Assert.Equal(900, schema.SetpointCo2Warnung);
        Assert.Equal(1300, schema.SetpointCo2Alarm);

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(schema.ToSchemaDto());

        Assert.Equal(900, geladen.SetpointCo2Warnung);
        Assert.Equal(1300, geladen.SetpointCo2Alarm);
        Assert.Contains("Warnschwelle: 900 ppm", Kapitel(geladen, "Co2Control"));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-50.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Co2Schwellen_UnbrauchbareEingabe_BleibtBeimBisherigenWert(double eingabe)
    {
        var schema = Anlage();
        schema.SetpointCo2Warnung = 900;

        schema.SetpointCo2Warnung = eingabe;
        schema.SetpointCo2Alarm = eingabe;

        Assert.Equal(900, schema.SetpointCo2Warnung);
        Assert.Equal(900, schema.DerivedControlConcept.Setpoints.Co2GrenzwertWarnung);
        Assert.Equal(new SetpointConfig().Co2GrenzwertAlarm, schema.SetpointCo2Alarm);
    }

    [Fact]
    public void Co2Schwellen_AlarmUnterWarnung_WirdBenannt()
    {
        var schema = Anlage();
        Assert.False(schema.HatCo2SchwellenHinweis);

        schema.SetpointCo2Warnung = 1200;
        schema.SetpointCo2Alarm = 1000;

        Assert.True(schema.HatCo2SchwellenHinweis);
        Assert.Contains("unter der Warnschwelle", schema.Co2SchwellenHinweis);

        schema.SetpointCo2Alarm = 1500;
        Assert.False(schema.HatCo2SchwellenHinweis);
    }

    [Fact]
    public void Startwerte_DerEingabefelder_SindDieDesModells()
    {
        var schema = Anlage();
        var start = new SetpointConfig();

        Assert.Equal(start.Co2GrenzwertWarnung, schema.SetpointCo2Warnung);
        Assert.Equal(start.Co2GrenzwertAlarm, schema.SetpointCo2Alarm);
        Assert.Equal(start.SollZulufttemperaturHeizen, schema.SetpointZuluftOhneRegister);
    }

    // ── Zuluft-Sollwert ohne Register ────────────────────────────────────────

    [Fact]
    public void ZuluftSollwert_OhneRegister_IstEinzugebenUndStehtImRegelkreis()
    {
        var schema = Anlage(wrg: true);
        Assert.True(schema.ZeigtZuluftSollwertOhneRegister);

        schema.SetpointZuluftOhneRegister = 18.5;

        var kreis = schema.RegelkreisModelle.Single(k => k.Key == "Zulufttemperatur");
        Assert.Equal(18.5, kreis.DefaultSollwert);
        Assert.Contains("Zulufttemperatur: Einzel-Regler, Sollwert 18" + Dezimal() + "5 °C", Kapitel(schema, "Regelkreise"));
        Assert.Contains("18" + Dezimal() + "5 °C", KapitelInAnsicht(schema, "Regelkreise"));
    }

    [Fact]
    public void ZuluftSollwert_MitLufterhitzer_GiltDerSollwertDerSequenz()
    {
        var schema = Anlage(wrg: true, erhitzer: true);

        Assert.False(schema.ZeigtZuluftSollwertOhneRegister);

        schema.HeaterSeqSollwert = 21;
        var kreis = schema.RegelkreisModelle.Single(k => k.Key == "Zulufttemperatur");
        Assert.Equal(21, kreis.DefaultSollwert);
    }

    [Fact]
    public void ZuluftSollwert_OhneWrgUndOhneRegister_KeinFeldUndKeinKreis()
    {
        var schema = Anlage(wrg: false);

        Assert.False(schema.ZeigtZuluftSollwertOhneRegister);
        Assert.DoesNotContain(schema.RegelkreisModelle, k => k.Key == "Zulufttemperatur");
    }

    [Fact]
    public void ZuluftSollwert_UnbrauchbareEingabe_BleibtBeimBisherigenWert()
    {
        var schema = Anlage();
        schema.SetpointZuluftOhneRegister = 19;

        schema.SetpointZuluftOhneRegister = double.NaN;

        Assert.Equal(19, schema.SetpointZuluftOhneRegister);
    }

    // ── Frostgrenzwert ───────────────────────────────────────────────────────

    [Fact]
    public void Frostgrenzwert_OhneLufterhitzer_IstImSicherheitsEditorErreichbar()
    {
        // Frostschutz der Anlage ein, Regelfunktion «Frostschutz-Steuerung» aus: der Begrenzer
        // steht im Funktionsbeschrieb, also muss sein Grenzwert einzugeben sein.
        var schema = Anlage(wrg: false, kuehler: true);
        Assert.True(schema.FrostschutzEnabled);
        Assert.False(schema.ReglFrostschutzSteuerung);

        Assert.Contains("Sicherheit", schema.AvailableSequenceModules);

        schema.SafetySeqFrostGrenzwert = 3;

        var frost = schema.RegelkreisModelle.Single(k => k.Key == "Frostschutz");
        Assert.Equal(3, frost.DefaultSollwert);
        Assert.Contains("Frostschutz (überlagert): Begrenzer-Regler, Sollwert 3 °C", Kapitel(schema, "Regelkreise"));
    }

    [Fact]
    public void Frostgrenzwert_MitLufterhitzer_IstEineZahlInBeidenEditoren()
    {
        // Editor des Lufterhitzers und Editor «Sicherheit» zeigen denselben Grenzwert: die
        // letzte Eingabe gilt, gleich an welcher Stelle.
        var schema = Anlage(wrg: true, erhitzer: true);

        schema.HeaterSeqFrostGrenzwert = 7;
        Assert.Equal(7, schema.SafetySeqFrostGrenzwert);
        Assert.Equal(7, schema.RegelkreisModelle.Single(k => k.Key == "Frostschutz").DefaultSollwert);

        schema.SafetySeqFrostGrenzwert = 3;
        Assert.Equal(3, schema.HeaterSeqFrostGrenzwert);
        Assert.Equal(3, schema.RegelkreisModelle.Single(k => k.Key == "Frostschutz").DefaultSollwert);
    }

    [Fact]
    public void Frostgrenzwert_FolgtDerSequenz_DieDenFrostschutzFuehrt()
    {
        var erhitzer = new ApparatInfo(1, ApparatTyp.Lufterhitzer, "Lufterhitzer");
        var cc = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { WrgEnabled = true, HeizregisterEnabled = true },
            HeaterSequence = new HeaterSequenceDefinition { FrostschutzEnabled = false, FrostGrenzwert_C = 7 },
            SafetySequence = new SafetySequenceDefinition { FrostschutzEnabled = true, FrostGrenzwert_C = 4 },
        };

        // Frostschutz am Erhitzer aus → Sicherheit führt
        Assert.Equal(4, FrostschutzLogik.Register(cc, hatErhitzer: true, hatKuehler: false)!.Grenzwert_C);

        // in beiden Editoren aus → kein Frostschutz der Register, kein Begrenzer
        cc.SafetySequence.FrostschutzEnabled = false;
        Assert.Null(FrostschutzLogik.Register(cc, hatErhitzer: true, hatKuehler: false));
        Assert.DoesNotContain(RegelkreisBuilder.Build(cc, new[] { erhitzer }), k => k.Key == "Frostschutz");

        // Erhitzer ein → sein Wert gilt vor dem der Sicherheit
        cc.HeaterSequence.FrostschutzEnabled = true;
        cc.SafetySequence.FrostschutzEnabled = true;
        Assert.Equal(7, FrostschutzLogik.Register(cc, hatErhitzer: true, hatKuehler: false)!.Grenzwert_C);
        Assert.Equal(7, RegelkreisBuilder.Build(cc, new[] { erhitzer }).Single(k => k.Key == "Frostschutz").DefaultSollwert);

        // Frostschutz der Anlage aus → nichts, gleich was in den Editoren steht
        cc.Safety.FrostschutzEnabled = false;
        Assert.Null(FrostschutzLogik.Register(cc, hatErhitzer: true, hatKuehler: false));
        Assert.DoesNotContain(RegelkreisBuilder.Build(cc, new[] { erhitzer }), k => k.Key == "Frostschutz");
    }

    [Fact]
    public void OhneRegisterUndOhneWrg_KeinFrostschutzImBeschrieb()
    {
        var schema = Anlage(wrg: false);
        Assert.True(schema.FrostschutzEnabled);

        Assert.Null(Kapitel(schema, "Safety.Frost"));
        Assert.DoesNotContain(schema.RegelkreisModelle, k => k.Key == "Frostschutz");
    }

    // ── Frostschutz-Text beschreibt nur, was die Anlage hat ──────────────────

    [Fact]
    public void FrostText_NurWrg_NenntWederHeizventilNochThermostat()
    {
        var text = Kapitel(Anlage(wrg: true), "Safety.Frost");

        Assert.NotNull(text);
        Assert.Contains("Wärmerückgewinnung", text);
        Assert.DoesNotContain("Heizventil", text);
        Assert.DoesNotContain("Frostschutzthermostat", text);
        Assert.DoesNotContain("Wasserrücklauf", text);
    }

    [Fact]
    public void FrostText_MitLufterhitzer_NenntThermostatUndHeizventil()
    {
        var text = Kapitel(Anlage(wrg: true, erhitzer: true), "Safety.Frost");

        Assert.NotNull(text);
        Assert.Contains("Frostschutzthermostat", text);
        Assert.Contains("Das Heizventil wird vollständig geöffnet (100 %).", text);
    }

    [Fact]
    public void FrostText_NurLuftkuehler_NenntThermostatOhneHeizventil()
    {
        var text = Kapitel(Anlage(wrg: false, kuehler: true), "Safety.Frost");

        Assert.NotNull(text);
        Assert.Contains("Frostschutzthermostat des Luftkühlers", text);
        Assert.DoesNotContain("Heizventil", text);
        Assert.DoesNotContain("Wasserrücklauf", text);
    }

    [Fact]
    public void FrostText_Schutzaktion_FolgtDerEingabeImSequenzEditor()
    {
        var schema = Anlage(wrg: true, erhitzer: true);
        Assert.Contains("Der Zuluftventilator wird gestoppt.", Kapitel(schema, "Safety.Frost"));

        schema.HeaterSeqFroststrategie = "Umluft";

        Assert.Contains("Umluftbetrieb", Kapitel(schema, "Safety.Frost"));
        Assert.Contains("Umluftbetrieb", KapitelInAnsicht(schema, "Safety.Frost"));
    }

    [Fact]
    public void FrostText_OhneErhitzer_SchutzaktionAusDerSicherheitssequenz()
    {
        var schema = Anlage(wrg: false, kuehler: true);

        schema.SafetySeqFroststrategie = "Umluft";

        Assert.Contains("Umluftbetrieb", Kapitel(schema, "Safety.Frost"));
    }

    // ── Freigabelogik ────────────────────────────────────────────────────────

    [Fact]
    public void Freigabe_Text_FolgtDerEingabeImSicherheitsEditor()
    {
        var schema = Anlage();
        Assert.Contains("ein Zeitprogramm (Schaltuhr)", Kapitel(schema, "StartStop"));

        schema.SafetySeqFreigabeLogik = "Externe Freigabe";
        Assert.Contains("ein externes Freigabesignal", Kapitel(schema, "StartStop"));

        // Von Hand geschaltet: keine Freigabe über ein Programm, Vor- und Nachlauf gelten weiter
        schema.SafetySeqFreigabeLogik = "Manuell";
        var text = Kapitel(schema, "StartStop");
        Assert.NotNull(text);
        Assert.Contains("von Hand", text);
        Assert.DoesNotContain("freigegeben", text);
    }

    // ── Sequenzen entfernter Apparate ────────────────────────────────────────

    [Fact]
    public void Regelkreis_EntfernterLufterhitzer_BestimmtNichtsMehr()
    {
        var schema = Anlage(wrg: true, erhitzer: true);
        schema.HeaterSeqSollwert = 24;
        schema.HeaterSeqKaskade = true;
        schema.SetpointZuluftOhneRegister = 19;

        schema.Devices.Remove(schema.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer));
        schema.OnRegeltechnikStateChanged();

        // Die Sequenz bleibt gespeichert, der Kreis richtet sich nach der Ausrüstung
        Assert.NotNull(schema.DerivedControlConcept.HeaterSequence);
        var kreis = schema.RegelkreisModelle.Single(k => k.Key == "Zulufttemperatur");
        Assert.Equal(19, kreis.DefaultSollwert);
        Assert.Null(kreis.KaskadeFuehrung);
        Assert.Equal(new[] { "WRG" }, kreis.Stellglieder.Select(s => s.Label));
    }

    [Fact]
    public void Regelkreis_AbgeschalteteWrg_IstKeinStellgliedMehr()
    {
        var erhitzer = new ApparatInfo(1, ApparatTyp.Lufterhitzer, "Lufterhitzer");
        var cc = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { WrgEnabled = false, HeizregisterEnabled = true },
            HeaterSequence = new HeaterSequenceDefinition { FrostschutzEnabled = false },
            WrgSequence = new WrgSequenceDefinition(),   // aus der Zeit mit Wärmerückgewinnung
        };

        var kreise = RegelkreisBuilder.Build(cc, new List<ApparatInfo> { erhitzer });

        var zuluft = kreise.Single(k => k.Key == "Zulufttemperatur");
        Assert.Equal(new[] { "Heizregister" }, zuluft.Stellglieder.Select(s => s.Label));
        Assert.DoesNotContain(kreise, k => k.Key == "Frostschutz");
    }

    // ── Sequenz-Editor aktualisiert die Ansicht ──────────────────────────────

    [Fact]
    public void SequenzEingabe_AktualisiertKapitelInDerAnsicht()
    {
        var schema = Anlage(wrg: true, erhitzer: true);

        schema.HeaterSeqSollwert = 23;

        Assert.Contains($"Sollwert Zulufttemperatur Heizfall: {23.0:F1} °C", KapitelInAnsicht(schema, "Heating"));
        Assert.Equal(23, schema.RegelkreisModelle.Single(k => k.Key == "Zulufttemperatur").DefaultSollwert);
    }

    [Fact]
    public void Sicherheitssequenz_GibtEsImmer_EingabenGehenNichtVerloren()
    {
        // Früher fehlte die Sequenz bei manueller Freigabe ohne Frost- und Brandschutz; der
        // Editor war dann sichtbar, schrieb aber ins Leere.
        var schema = new SchemaViewModel { WrgEnabled = false, FrostschutzEnabled = false };
        schema.RestoreControlConceptUserValues(new ControlConceptDefinition
        {
            OperatingMode = new OperatingModeConfig { Startlogik = StartlogikTyp.Manuell },
        });
        schema.OnRegeltechnikStateChanged();

        Assert.NotNull(schema.DerivedControlConcept.SafetySequence);
        Assert.Contains("Sicherheit", schema.AvailableSequenceModules);

        schema.SafetySeqNachlaufzeit = 7;
        Assert.Equal(7, schema.DerivedControlConcept.SafetySequence!.Nachlaufzeit_min);
    }

    // ── Öffnen einer Projektdatei ────────────────────────────────────────────

    [Fact]
    public void ProjektdateiOeffnen_FunktionsbeschriebGleichWieVorDemSpeichern()
    {
        // Geänderte Stufengrenzen und Freigabelogik stehen nach dem Öffnen im Bericht und in
        // der Ansicht – nicht die Startwerte.
        var schema = Anlage(wrg: true, erhitzer: true);
        schema.Devices.Add(new DeviceViewModel(903, Medium.Zuluft, "Ventilator ZUL", 800, 0)
        {
            Typ = ApparatTyp.Ventilator, Width = 40, Height = 40,
        });
        schema.ReglCo2Steuerung = true;
        schema.OnRegeltechnikStateChanged();
        Assert.True(schema.OperatingStageRows.Count >= 2);

        schema.OperatingStageRows[0].UpperBound = 777;
        schema.OperatingStageRows[1].LowerBound = 777;
        schema.SafetySeqFreigabeLogik = "Externe Freigabe";
        schema.SetpointCo2Warnung = 950;
        schema.HeaterSeqSollwert = 21.5;
        schema.OnRegeltechnikStateChanged();

        static string Bericht(SchemaViewModel s) => string.Join("\n",
            s.GenerateFunktionsbeschriebBlocks().Select(b => $"[{b.SectionKey}] {b.Heading}: {b.Content}"));
        static string Ansicht(SchemaViewModel s) => string.Join("\n",
            s.FunctionBlocks.Select(b => $"[{b.SectionKey}] {b.Heading}: {b.Content}"));

        var vorher = Bericht(schema);
        Assert.Contains("777 ppm", vorher);
        Assert.Equal(vorher, Ansicht(schema));

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(schema.ToSchemaDto());

        Assert.Equal(vorher, Bericht(geladen));
        Assert.Equal(vorher, Ansicht(geladen));
        Assert.Equal(schema.AvailableSequenceModules, geladen.AvailableSequenceModules);
    }

    private static string Dezimal()
        => System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
}
