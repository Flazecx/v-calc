using System;
using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Regeltechnik;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Funktionsbeschrieb;

/// <summary>
/// Jedes Feld der Sequenz-Editoren (Wärmerückgewinnung, Lufterhitzer, Luftkühler, Befeuchter,
/// Sicherheit) steht im Funktionsbeschrieb: Eine Eingabe ändert den Text des Kapitels. Angaben,
/// die auch an anderer Stelle stehen (Regelart, Regelfunktion, Detailkarte, «FOL min» im
/// Schema), sind dieselbe Angabe – der Beschrieb kann sich nicht widersprechen.
/// </summary>
public class SequenzFelderImBeschriebTests
{
    private static SchemaViewModel Anlage(
        bool wrg = true, bool erhitzer = false, bool kuehler = false, bool befeuchter = false)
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
        if (befeuchter)
            schema.Devices.Add(new DeviceViewModel(904, Medium.Zuluft, "Befeuchter", 760, 0)
            {
                Typ = ApparatTyp.Befeuchter, Width = 40, Height = 40,
            });
        schema.OnRegeltechnikStateChanged();
        return schema;
    }

    private static AnlageContentVm Tab(bool erhitzer = true)
    {
        var anlage = new AnlageViewModel { Name = "Anlage 1" };
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        var tab = new AnlageContentVm(
            anlage, new SystemSizingViewModel(new RoomsViewModel()), new TemperaturenViewModel(), fd, maint, ibn);

        tab.Schema.WrgEnabled = true;
        if (erhitzer && !tab.Schema.Devices.Any(d => d.Typ == ApparatTyp.Lufterhitzer))
            tab.Schema.Devices.Add(new DeviceViewModel(901, Medium.Zuluft, "Lufterhitzer", 600, 0)
            {
                Typ = ApparatTyp.Lufterhitzer, Width = 40, Height = 40,
            });
        tab.Schema.OnRegeltechnikStateChanged();
        return tab;
    }

    private static string Kapitel(SchemaViewModel schema, string schluessel)
        => schema.GenerateFunktionsbeschriebBlocks().SingleOrDefault(b => b.SectionKey == schluessel)?.Content ?? "";

    private static string Bericht(SchemaViewModel s) => string.Join("\n",
        s.GenerateFunktionsbeschriebBlocks().Select(b => $"[{b.SectionKey}] {b.Heading}: {b.Content}"));

    private static string Ansicht(SchemaViewModel s) => string.Join("\n",
        s.FunctionBlocks.Select(b => $"[{b.SectionKey}] {b.Heading}: {b.Content}"));

    // ── Jedes Feld ändert seinen Kapiteltext ─────────────────────────────────

    /// <summary>Feld, Kapitel und eine Eingabe, die vom Startwert abweicht.</summary>
    public static IEnumerable<object[]> Felder()
    {
        object[] F(string feld, string kapitel, Action<SchemaViewModel> eingabe) => new object[] { feld, kapitel, eingabe };

        // Wärmerückgewinnung
        yield return F("WRG Priorität", "HeatRecovery", s => s.WrgSeqPrioritaet = "Nach Heizregister");
        yield return F("WRG Feuchterückgewinnung", "HeatRecovery", s => s.WrgSeqFeuchterueckgewinnung = true);
        yield return F("WRG Spülzone", "HeatRecovery", s => s.WrgSeqSpuelzone = true);
        yield return F("WRG Drehzahlregelung", "HeatRecovery", s => s.WrgSeqDrehzahlregelung = false);
        yield return F("WRG Bypass vorhanden", "HeatRecovery", s => s.WrgSeqBypassEnabled = false);
        yield return F("WRG Bypass-Umschaltpunkt", "HeatRecovery", s => s.WrgSeqBypassUmschaltpunkt = 19.5);
        yield return F("WRG Freigabe nach Aussentemperatur", "HeatRecovery", s => s.WrgSeqFreigabeNachAussen = false);
        yield return F("WRG Freigabe-Grenzwert", "HeatRecovery", s => s.WrgSeqFreigabeGrenzwert = 14.5);

        // Lufterhitzer
        yield return F("Erhitzer Medium", "Heating", s => s.HeaterSeqMedium = "Dampf");
        yield return F("Erhitzer Sollwert", "Heating", s => s.HeaterSeqSollwert = 21.5);
        yield return F("Erhitzer Kaskade", "Heating", s => s.HeaterSeqKaskade = true);
        yield return F("Erhitzer WRG-Vorrang", "HeatRecovery", s => s.HeaterSeqWrgVorrang = false);
        yield return F("Erhitzer Freigabe nach Aussentemperatur", "Heating", s => s.HeaterSeqFreigabeNachAussen = false);
        yield return F("Erhitzer Freigabe-Grenzwert", "Heating", s => s.HeaterSeqFreigabeGrenzwert = 14.5);
        yield return F("Erhitzer Frostschutz", "Safety.Frost", s => s.HeaterSeqFrostschutzEnabled = false);
        yield return F("Erhitzer Froststrategie", "Safety.Frost", s => s.HeaterSeqFroststrategie = "Umluft");
        yield return F("Erhitzer Frost-Grenzwert", "Safety.Frost", s => s.HeaterSeqFrostGrenzwert = 6.5);
        yield return F("Erhitzer Vorlauf max.", "Heating", s => s.HeaterSeqVorlaufMax = 65);

        // Luftkühler
        yield return F("Kühler Medium", "Cooling", s => s.CoolerSeqMedium = "DX");
        yield return F("Kühler Sollwert", "Cooling", s => s.CoolerSeqSollwert = 17.5);
        yield return F("Kühler Kaskade", "Cooling", s => s.CoolerSeqKaskade = true);
        // Startwert hängt davon ab, ob die Anlage einen Bypass hat – darum umschalten
        yield return F("Kühler Vorrang freie Kühlung", "Cooling", s => s.CoolerSeqFreeCoolingVorrang = !s.CoolerSeqFreeCoolingVorrang);
        yield return F("Kühler Umschaltpunkt", "Cooling", s => s.CoolerSeqUmschaltpunkt = 23.5);
        yield return F("Kühler min. Zulufttemperatur", "Cooling", s => s.CoolerSeqMinZuluft = 15.5);
        yield return F("Kühler Taupunktbegrenzung", "Cooling", s => s.CoolerSeqTaupunktbegrenzung = false);
        yield return F("Kühler Taupunkt-Grenzwert", "Cooling", s => s.CoolerSeqTaupunktGrenzwert = 13.5);
        yield return F("Kühler Vorlauf min.", "Cooling", s => s.CoolerSeqVorlaufMin = 8.5);

        // Befeuchter
        yield return F("Befeuchter Medium", "Humidifier", s => s.HumidifierSeqMedium = "Spray");
        yield return F("Befeuchter Sollwert min.", "Humidifier", s => s.HumidifierSeqSollwertMin = 35);
        yield return F("Befeuchter Sollwert max.", "Humidifier", s => s.HumidifierSeqSollwertMax = 55);
        yield return F("Befeuchter Freigabe nur im Betrieb", "Humidifier", s => s.HumidifierSeqFreigabeNachBetrieb = false);
        yield return F("Befeuchter max. Zuluftfeuchte", "Humidifier", s => s.HumidifierSeqMaxZuluftfeuchte = 75);
        yield return F("Befeuchter Maximalbegrenzung", "Humidifier", s => s.HumidifierSeqTaupunktueberwachung = false);
        yield return F("Befeuchter Hygiene-Spülzyklus", "Humidifier", s => s.HumidifierSeqHygieneEnabled = true);
        yield return F("Befeuchter Hygiene-Intervall", "Humidifier",
            s => { s.HumidifierSeqHygieneEnabled = true; s.HumidifierSeqHygieneIntervall = 12; });

        // Sicherheit
        yield return F("Sicherheit Frostschutz", "Safety.Frost", s => s.SafetySeqFrostschutzEnabled = false);
        yield return F("Sicherheit Frost-Grenzwert", "Safety.Frost", s => s.SafetySeqFrostGrenzwert = 6.5);
        yield return F("Sicherheit Froststrategie", "Safety.Frost", s => s.SafetySeqFroststrategie = "Umluft");
        yield return F("Sicherheit Frost-Verzögerung", "Safety.Frost", s => s.SafetySeqFrostVerzoegerung = 45);
        yield return F("Sicherheit Brandfall", "Safety.Fire", s => s.SafetySeqBrandfallEnabled = false);
        yield return F("Sicherheit Brandschutzklappen schliessen", "Safety.Fire", s => s.SafetySeqBrandfallKlappen = false);
        yield return F("Sicherheit Ventilatoren stoppen", "Safety.Fire", s => s.SafetySeqBrandfallVentStop = false);
        yield return F("Sicherheit Brandfall-Verzögerung", "Safety.Fire", s => s.SafetySeqBrandfallVerzoegerung = 20);
        yield return F("Sicherheit Freigabe-Logik", "StartStop", s => s.SafetySeqFreigabeLogik = "Kombiniert");
        yield return F("Sicherheit Nachlauf", "StartStop", s => s.SafetySeqNachlaufEnabled = false);
        yield return F("Sicherheit Nachlaufzeit", "StartStop", s => s.SafetySeqNachlaufzeit = 8);
        yield return F("Sicherheit Vorlauf", "StartStop", s => s.SafetySeqVorlaufEnabled = true);
        yield return F("Sicherheit Vorlaufzeit", "StartStop",
            s => { s.SafetySeqVorlaufEnabled = true; s.SafetySeqVorlaufzeit = 9; });
    }

    [Theory]
    [MemberData(nameof(Felder))]
    public void JedesFeld_AendertSeinenKapiteltext(string feld, string kapitel, Action<SchemaViewModel> eingabe)
    {
        var schema = Anlage(wrg: true, erhitzer: true, kuehler: true, befeuchter: true);
        schema.ReglBrandfall = true;
        schema.OnRegeltechnikStateChanged();

        // Vergleichsstand für die Felder, die erst mit ihrem Schalter gelten
        if (feld.Contains("Hygiene-Intervall")) schema.HumidifierSeqHygieneEnabled = true;
        if (feld.Contains("Vorlaufzeit")) schema.SafetySeqVorlaufEnabled = true;

        // … und für das Feld, das es nur bei einer Bauart gibt
        if (feld.Contains("Spülzone"))
        {
            schema.SelectedWrgTyp = WrgTyp.Rotationswaermetauscher;
            schema.OnRegeltechnikStateChanged();
        }

        var vorher = Kapitel(schema, kapitel);
        Assert.NotEqual("", vorher);

        eingabe(schema);

        var nachher = Kapitel(schema, kapitel);
        Assert.True(vorher != nachher, $"«{feld}» ändert das Kapitel «{kapitel}» nicht:\n{nachher}");

        // Ansicht und Bericht nennen dasselbe
        Assert.Equal(Bericht(schema), Ansicht(schema));
    }

    [Fact]
    public void JedesFeld_DerEditoren_IstInDerListe()
    {
        // Kommt ein Feld dazu, muss es in die Liste oben – sonst bleibt es unbemerkt ohne Wirkung.
        var eigenschaften = typeof(SchemaViewModel).GetProperties()
            .Where(p => p.CanWrite && (p.Name.StartsWith("WrgSeq") || p.Name.StartsWith("HeaterSeq")
                || p.Name.StartsWith("CoolerSeq") || p.Name.StartsWith("HumidifierSeq") || p.Name.StartsWith("SafetySeq")))
            .Select(p => p.Name)
            .ToList();

        Assert.Equal(48, eigenschaften.Count);
        Assert.Equal(48, Felder().Count());
    }

    // ── Texte nennen die eingegebenen Zahlen ─────────────────────────────────

    [Fact]
    public void Wrg_Kapitel_NenntDieEingaben()
    {
        var schema = Anlage(wrg: true, erhitzer: true);

        schema.WrgSeqFeuchterueckgewinnung = true;
        schema.WrgSeqSpuelzone = true;
        schema.WrgSeqFreigabeGrenzwert = 16;
        schema.WrgSeqBypassUmschaltpunkt = 19;

        var text = Kapitel(schema, "HeatRecovery");
        Assert.Contains("Neben Wärme wird auch Feuchte aus der Abluft zurückgewonnen.", text);
        Assert.Contains($"solange die Aussentemperatur unter {16.0:F1} °C liegt", text);
        Assert.Contains($"Über {19.0:F1} °C Aussentemperatur öffnet die Bypassklappe", text);
        Assert.Contains("In der Heizsequenz hat sie Vorrang", text);

        // Der Plattenwärmetauscher hat keine Spülzone – die Angabe bleibt gespeichert, steht aber nicht im Text.
        Assert.DoesNotContain("Spülzone", text);
    }

    // ── Der Text nennt nur, was die Bauart hat ───────────────────────────────

    /// <summary>Alle Schalter gesetzt – wie nach einem Wechsel der Bauart, bei dem die Angaben gespeichert bleiben.</summary>
    private static string WrgKapitelMitAllenSchaltern(WrgTyp typ)
    {
        var schema = Anlage(wrg: true, erhitzer: true);
        schema.WrgSeqFeuchterueckgewinnung = true;
        schema.WrgSeqSpuelzone = true;
        schema.WrgSeqBypassEnabled = true;
        schema.SelectedWrgTyp = typ;
        schema.OnRegeltechnikStateChanged();
        return Kapitel(schema, "HeatRecovery");
    }

    [Fact]
    public void Wrg_Rotor_NenntSpuelzoneUndDrehzahl_AberKeineBypassklappe()
    {
        var text = WrgKapitelMitAllenSchaltern(WrgTyp.Rotationswaermetauscher);

        Assert.Contains("Eine Spülzone verhindert, dass Abluft in die Zuluft verschleppt wird.", text);
        Assert.Contains("Neben Wärme wird auch Feuchte aus der Abluft zurückgewonnen.", text);
        Assert.Contains("Drehzahl des Rotors", text);
        Assert.DoesNotContain("Bypass", text);
    }

    [Fact]
    public void Wrg_Kreislaufverbund_NenntWederBypassklappeNochSpuelzoneNochFeuchte()
    {
        var text = WrgKapitelMitAllenSchaltern(WrgTyp.KVS);

        Assert.Contains("Regelventil des Kreislaufs", text);
        Assert.DoesNotContain("Bypass", text);
        Assert.DoesNotContain("Spülzone", text);
        Assert.DoesNotContain("Feuchte", text);
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher, true, false, true)]
    [InlineData(WrgTyp.Rotationswaermetauscher, false, true, true)]
    [InlineData(WrgTyp.KVS, false, false, false)]
    public void Wrg_Editor_BietetNurAnWasDieBauartHat(WrgTyp typ, bool bypassklappe, bool spuelzone, bool feuchte)
    {
        var schema = Anlage(wrg: true);
        schema.SelectedWrgTyp = typ;

        Assert.Equal(bypassklappe, schema.WrgHatBypassklappe);
        Assert.Equal(spuelzone, schema.WrgHatSpuelzone);
        Assert.Equal(feuchte, schema.WrgKannFeuchteZurueckgewinnen);
    }

    [Fact]
    public void Wrg_OhneLufterhitzer_NenntKeineHeizsequenz()
    {
        var schema = Anlage(wrg: true);

        Assert.DoesNotContain("Heizsequenz", Kapitel(schema, "HeatRecovery"));
    }

    [Fact]
    public void Erhitzer_Elektrisch_OhneVentilUndOhneFrostschutzDesRegisters()
    {
        var schema = Anlage(wrg: false, erhitzer: true);
        Assert.Contains("Heizventil", Kapitel(schema, "Heating"));
        Assert.NotEqual("", Kapitel(schema, "Safety.Frost"));

        schema.HeaterSeqMedium = "Elektrisch";

        var text = Kapitel(schema, "Heating");
        Assert.Contains("Elektro-Lufterhitzer", text);
        Assert.DoesNotContain("Heizventil", text);
        Assert.DoesNotContain("Vorlauftemperatur", text);
        // nichts mehr, was einfrieren kann
        Assert.Equal("", Kapitel(schema, "Safety.Frost"));
        Assert.DoesNotContain(schema.RegelkreisModelle, k => k.Key == "Frostschutz");
        Assert.False(schema.HeaterSeqKannEinfrieren);
    }

    [Fact]
    public void Kuehler_Direktverdampfer_OhneKuehlventilUndVorlauf()
    {
        var schema = Anlage(wrg: false, kuehler: true);

        schema.CoolerSeqMedium = "DX";

        var text = Kapitel(schema, "Cooling");
        Assert.Contains("Direktverdampfer", text);
        Assert.DoesNotContain("Kühlventil", text);
        Assert.DoesNotContain("Kaltwasser", text);
        Assert.False(schema.CoolerSeqMitWasser);
    }

    [Fact]
    public void Befeuchter_Sollwert_IstDerUntereGrenzwert_ImTextUndImRegelkreis()
    {
        var schema = Anlage(wrg: false, befeuchter: true);

        schema.HumidifierSeqSollwertMin = 35;
        schema.HumidifierSeqSollwertMax = 55;

        var text = Kapitel(schema, "Humidifier");
        Assert.Contains("unter den Sollwert von 35 % r.F. fällt", text);
        Assert.Contains("zwischen 35 und 55 % r.F.", text);
        Assert.Equal(35, schema.RegelkreisModelle.Single(k => k.Key == "Feuchte").DefaultSollwert);
    }

    [Fact]
    public void Brandfall_Text_FolgtDenEingaben()
    {
        var schema = Anlage();
        schema.ReglBrandfall = true;

        Assert.Contains("werden sofort alle Ventilatoren gestoppt und die Brandschutzklappen (BSK) geschlossen",
            Kapitel(schema, "Safety.Fire"));
        Assert.Contains("Brandmeldeanlage", Kapitel(schema, "Safety.Fire"));

        schema.SafetySeqBrandfallVerzoegerung = 20;
        schema.SafetySeqBrandfallKlappen = false;

        var text = Kapitel(schema, "Safety.Fire");
        Assert.Contains("werden nach 20 s alle Ventilatoren gestoppt.", text);
        Assert.DoesNotContain("Brandschutzklappen", text);
    }

    [Fact]
    public void VorUndNachlauf_StehenMitIhrerZeitImText()
    {
        var schema = Anlage();

        schema.SafetySeqVorlaufEnabled = true;
        schema.SafetySeqVorlaufzeit = 4;
        schema.SafetySeqNachlaufzeit = 12;

        var text = Kapitel(schema, "StartStop");
        Assert.Contains("Vorlaufzeit von 4 min", text);
        Assert.Contains("laufen die Ventilatoren 12 min nach", text);

        schema.SafetySeqNachlaufEnabled = false;
        Assert.Contains("ohne Nachlauf", Kapitel(schema, "StartStop"));
    }

    // ── Frostgrenze der Wärmerückgewinnung = «FOL min» der Auslegung ─────────

    [Fact]
    public void WrgFrostgrenze_Plattentauscher_IstFolMinAusDemSchema()
    {
        var schema = Anlage(wrg: true);
        schema.SelectedWrgTyp = WrgTyp.Plattentauscher;
        schema.FrostLimit_C_text = "2,5";

        Assert.True(schema.WrgFolMinWirksam);
        Assert.Equal(2.5, schema.DerivedControlConcept.Safety.WrgFolMin_C);

        var frost = Kapitel(schema, "Safety.Frost");
        Assert.Contains($"Sinkt die Fortlufttemperatur nach der Wärmerückgewinnung unter {2.5:F1} °C", frost);
        Assert.Contains("Bypassklappe öffnen", frost);

        var kreis = schema.RegelkreisModelle.Single(k => k.Key == "VereisungsschutzWrg");
        Assert.Equal(2.5, kreis.DefaultSollwert);
        Assert.Contains($"Frostgrenze Wärmerückgewinnung (FOL min): {2.5:0.0} °C", Kapitel(schema, "Auslegung"));
        Assert.Contains("«FOL min» im Schema", schema.WrgFrostgrenzeText);
    }

    [Fact]
    public void WrgFrostgrenze_FolgtDerEingabeImSchema()
    {
        var schema = Anlage(wrg: true);
        schema.SelectedWrgTyp = WrgTyp.Plattentauscher;
        schema.FrostLimit_C_text = "1";
        Assert.Equal(1, schema.RegelkreisModelle.Single(k => k.Key == "VereisungsschutzWrg").DefaultSollwert);

        schema.FrostLimit_C_text = "4";

        Assert.Equal(4, schema.RegelkreisModelle.Single(k => k.Key == "VereisungsschutzWrg").DefaultSollwert);
        Assert.Contains($"unter {4.0:F1} °C", Kapitel(schema, "Safety.Frost"));
        Assert.Equal(Bericht(schema), Ansicht(schema));
    }

    [Theory]
    [InlineData(WrgTyp.Rotationswaermetauscher, "Drehzahl des Rotors zurücknehmen")]
    [InlineData(WrgTyp.KVS, "Regelventil des Kreislaufs zurücknehmen")]
    public void WrgFrostgrenze_OhneWirkungInDerAuslegung_NenntKeineZahl(WrgTyp typ, string schutzaktion)
    {
        // Die Auslegung wendet «FOL min» beim Plattentauscher an. Wo sie es nicht tut, nennt der
        // Beschrieb keinen Grenzwert, den die Berechnung nicht kennt.
        var schema = Anlage(wrg: true);
        schema.SelectedWrgTyp = typ;
        schema.FrostLimit_C_text = "2,5";

        Assert.False(schema.WrgFolMinWirksam);
        Assert.Null(schema.DerivedControlConcept.Safety.WrgFolMin_C);

        var frost = Kapitel(schema, "Safety.Frost");
        Assert.Contains("Die Wärmerückgewinnung wird vor Vereisung geschützt", frost);
        Assert.DoesNotContain("2.5", frost);
        Assert.DoesNotContain("2,5", frost);
        Assert.DoesNotContain(schema.RegelkreisModelle, k => k.Key == "VereisungsschutzWrg");
        Assert.DoesNotContain("FOL min", Kapitel(schema, "Auslegung"));

        var verriegelung = new ControlConceptGenerator().Generate(schema.DerivedControlConcept).GeneratedInterlocks
            .Single(v => v.Description == "Vereisungsschutz Wärmerückgewinnung");
        Assert.Equal(schutzaktion, verriegelung.Action);
    }

    [Fact]
    public void WrgFrostgrenze_FrostschutzImSchemaAus_KeinVereisungsschutz()
    {
        var schema = Anlage(wrg: true);
        schema.SelectedWrgTyp = WrgTyp.Plattentauscher;

        schema.FrostschutzEnabled = false;

        Assert.False(schema.WrgFolMinWirksam);
        Assert.Equal("", Kapitel(schema, "Safety.Frost"));
        Assert.DoesNotContain(schema.RegelkreisModelle, k => k.Key == "VereisungsschutzWrg");
        Assert.StartsWith("aus", schema.WrgFrostgrenzeText);
    }

    [Fact]
    public void AlteProjektdatei_MitFrostfeldDerWrgSequenz_LaesstSichOeffnen()
    {
        // Das frühere Feld «Frost-Grenzwert» der WRG-Sequenz und der Schalter
        // «Frostschutz-Integration» sind entfallen; Dateien, die sie enthalten, öffnen weiter.
        const string json = """
            {
              "Prioritaet": 2,
              "FeuchterueckgewinnungEnabled": true,
              "BypassUmschaltpunkt_C": 17.5,
              "FrostschutzIntegration": true,
              "MinAussentemperaturFrost_C": -7.5
            }
            """;

        var seq = System.Text.Json.JsonSerializer.Deserialize<WrgSequenceDefinition>(json)!;

        Assert.Equal(WrgPrioritaet.Parallel, seq.Prioritaet);
        Assert.True(seq.FeuchterueckgewinnungEnabled);
        Assert.Equal(17.5, seq.BypassUmschaltpunkt_C);
    }

    [Fact]
    public void Wrg_Startwerte_FreigabeUndBypassPassenZusammen()
    {
        // Mit den Startwerten läuft die Wärmerückgewinnung bis zu der Aussentemperatur, bei der
        // der Bypass öffnet. Dazwischen liegt kein Bereich, in dem sie gesperrt und der Bypass
        // noch geschlossen wäre.
        var start = new WrgSequenceDefinition();
        Assert.True(start.BypassEnabled);
        Assert.True(start.FreigabeNachAussentemperatur);
        Assert.Equal(start.BypassUmschaltpunkt_C, start.FreigabeGrenzwert_C);

        var schema = Anlage(wrg: true);
        Assert.Equal(start.FreigabeGrenzwert_C, schema.WrgSeqFreigabeGrenzwert);
        Assert.Equal(start.BypassUmschaltpunkt_C, schema.WrgSeqBypassUmschaltpunkt);

        var text = Kapitel(schema, "HeatRecovery");
        Assert.Contains($"solange die Aussentemperatur unter {18.0:F1} °C liegt", text);
        Assert.Contains($"Über {18.0:F1} °C Aussentemperatur öffnet die Bypassklappe", text);
    }

    [Fact]
    public void Befeuchter_WirdNichtNachAussentemperaturGesperrt()
    {
        // Befeuchtet wird gerade bei kalter, trockener Aussenluft. Eine Sperre unter einer
        // Aussentemperatur widerspräche dem; das frühere Feld dazu ist entfallen.
        var schema = Anlage(befeuchter: true);

        var kapitel = Kapitel(schema, "Humidifier");

        Assert.Contains("befeuchter", kapitel);
        Assert.DoesNotContain("Aussentemperatur", kapitel);
        Assert.DoesNotContain("gesperrt", kapitel);
    }

    // ── Eine Angabe, mehrere Eingabestellen ──────────────────────────────────

    [Fact]
    public void Kaskade_SchalterImEditor_StelltDieRegelartDesApparats()
    {
        var schema = Anlage(wrg: false, erhitzer: true);
        var erhitzer = schema.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);
        Assert.False(schema.HeaterSeqKaskade);

        schema.HeaterSeqKaskade = true;

        Assert.Equal("Kaskadenregelung (Raum/Zuluft)", erhitzer.RegelTyp);
        Assert.Contains("Kaskadenregelung", Kapitel(schema, "Heating"));
        Assert.Equal(ReglerArt.Kaskade, schema.RegelkreisModelle.Single(k => k.Key == "Zulufttemperatur").ReglerArt);

        schema.HeaterSeqKaskade = false;

        Assert.Equal("Einfache Zulufttemperaturregelung", erhitzer.RegelTyp);
        Assert.DoesNotContain("Kaskadenregelung", Kapitel(schema, "Heating"));
    }

    [Fact]
    public void Kaskade_RegelartDesApparats_StelltDenSchalterImEditor()
    {
        var schema = Anlage(wrg: false, erhitzer: true, kuehler: true);
        var kuehler = schema.Devices.Single(d => d.Typ == ApparatTyp.Luftkuehler);

        kuehler.RegelTyp = "Kaskadenregelung (Raum/Zuluft)";

        Assert.True(schema.CoolerSeqKaskade);
        Assert.False(schema.HeaterSeqKaskade);
        Assert.Contains("Kaskadenregelung", Kapitel(schema, "Cooling"));
        Assert.DoesNotContain("Kaskadenregelung", Kapitel(schema, "Heating"));

        kuehler.RegelTyp = "Witterungsgeführte Regelung";

        Assert.False(schema.CoolerSeqKaskade);
    }

    [Fact]
    public void WrgVorrang_UndPrioritaet_SindDieselbeAngabe()
    {
        var schema = Anlage(wrg: true, erhitzer: true);
        Assert.True(schema.HeaterSeqWrgVorrang);
        Assert.Equal("Vor Heizregister", schema.WrgSeqPrioritaet);

        schema.HeaterSeqWrgVorrang = false;
        Assert.Equal("Parallel", schema.WrgSeqPrioritaet);
        Assert.Contains("gleichzeitig ausgesteuert", Kapitel(schema, "HeatRecovery"));

        schema.WrgSeqPrioritaet = "Nach Heizregister";
        Assert.False(schema.HeaterSeqWrgVorrang);

        schema.WrgSeqPrioritaet = "Vor Heizregister";
        Assert.True(schema.HeaterSeqWrgVorrang);

        // Der Schalter übersteht den Neuaufbau des Regelkonzepts
        schema.WrgSeqPrioritaet = "Parallel";
        schema.OnRegeltechnikStateChanged();
        Assert.False(schema.HeaterSeqWrgVorrang);
        Assert.Equal("Parallel", schema.WrgSeqPrioritaet);
    }

    [Fact]
    public void Prioritaet_Parallel_RegelkreisSteuertBeideGleichzeitigAus()
    {
        var schema = Anlage(wrg: true, erhitzer: true);
        var vorher = schema.RegelkreisModelle.Single(k => k.Key == "Zulufttemperatur").Stellglieder;
        Assert.NotEqual(vorher[0].SplitVon, vorher[1].SplitVon);

        schema.WrgSeqPrioritaet = "Parallel";

        var stell = schema.RegelkreisModelle.Single(k => k.Key == "Zulufttemperatur").Stellglieder;
        Assert.Equal(2, stell.Count);
        Assert.All(stell, s => { Assert.Equal(50, s.SplitVon); Assert.Equal(100, s.SplitBis); });
    }

    [Fact]
    public void Brandfall_SchalterImEditor_IstDieRegelfunktion()
    {
        var schema = Anlage();
        Assert.False(schema.ReglBrandfall);
        Assert.False(schema.SafetySeqBrandfallEnabled);
        Assert.Equal("", Kapitel(schema, "Safety.Fire"));

        schema.SafetySeqBrandfallEnabled = true;

        Assert.True(schema.ReglBrandfall);
        Assert.NotEqual("", Kapitel(schema, "Safety.Fire"));

        schema.ReglBrandfall = false;

        Assert.False(schema.SafetySeqBrandfallEnabled);
        Assert.Equal("", Kapitel(schema, "Safety.Fire"));
    }

    [Fact]
    public void Frostschutz_SchalterUndStrategie_SindInBeidenEditorenDieselben()
    {
        var schema = Anlage(wrg: false, erhitzer: true);

        schema.SafetySeqFroststrategie = "Umluft";
        Assert.Equal("Umluft", schema.HeaterSeqFroststrategie);
        Assert.Contains("Umluftbetrieb", Kapitel(schema, "Safety.Frost"));

        schema.HeaterSeqFrostschutzEnabled = false;
        Assert.False(schema.SafetySeqFrostschutzEnabled);
        Assert.Equal("", Kapitel(schema, "Safety.Frost"));
        Assert.DoesNotContain(schema.RegelkreisModelle, k => k.Key == "Frostschutz");

        schema.SafetySeqFrostschutzEnabled = true;
        Assert.True(schema.HeaterSeqFrostschutzEnabled);
        Assert.NotEqual("", Kapitel(schema, "Safety.Frost"));
    }

    [Fact]
    public void Frostschutz_AeltereDatei_MitVerschiedenenWerten_BehaeltWasWirkte()
    {
        // Lufterhitzer 7 °C (Frostschutz ein), Sicherheit 4 °C: bisher galt der Lufterhitzer.
        var schema = new SchemaViewModel { WrgEnabled = false };
        schema.Devices.Add(new DeviceViewModel(901, Medium.Zuluft, "Lufterhitzer", 600, 0)
        {
            Typ = ApparatTyp.Lufterhitzer, Width = 40, Height = 40,
        });
        schema.RestoreControlConceptUserValues(new ControlConceptDefinition
        {
            HeaterSequence = new HeaterSequenceDefinition { FrostschutzEnabled = true, FrostGrenzwert_C = 7 },
            SafetySequence = new SafetySequenceDefinition { FrostschutzEnabled = false, FrostGrenzwert_C = 4 },
        });
        schema.OnRegeltechnikStateChanged();

        Assert.Equal(7, schema.RegelkreisModelle.Single(k => k.Key == "Frostschutz").DefaultSollwert);
        Assert.Equal(7, schema.SafetySeqFrostGrenzwert);
        Assert.True(schema.SafetySeqFrostschutzEnabled);
    }

    [Fact]
    public void Detailkarte_Frost_GiltFuerDieSequenzUndUmgekehrt()
    {
        var tab = Tab();
        var o = tab.FunctionalDescription.Options;

        o.FrostschutzAusloesetemperatur = "6,5";

        Assert.Equal(6.5, tab.Schema.HeaterSeqFrostGrenzwert, 9);
        Assert.Equal(6.5, tab.Schema.SafetySeqFrostGrenzwert, 9);
        Assert.Equal(6.5, tab.Schema.RegelkreisModelle.Single(k => k.Key == "Frostschutz").DefaultSollwert);
        Assert.Equal("", tab.Schema.SollwertKonfliktText);
        // die Eingabe bleibt stehen, wie sie getippt wurde
        Assert.Equal("6,5", o.FrostschutzAusloesetemperatur);

        tab.Schema.SafetySeqFrostGrenzwert = 4;

        Assert.Equal("4", o.FrostschutzAusloesetemperatur);
        Assert.Contains("Frostschutz-Auslösetemperatur: 4 °C", Kapitel(tab.Schema, "Auslegung"));
        Assert.Contains($"Frostschutzgrenzwerts von {4.0:F1} °C", Kapitel(tab.Schema, "Safety.Frost"));
    }

    [Fact]
    public void Detailkarte_Frost_LeereOderUnlesbareEingabe_AendertNichts()
    {
        var tab = Tab();
        var vorher = tab.Schema.HeaterSeqFrostGrenzwert;

        tab.FunctionalDescription.Options.FrostschutzAusloesetemperatur = "kalt";
        tab.FunctionalDescription.Options.FrostschutzAusloesetemperatur = "";

        Assert.Equal(vorher, tab.Schema.HeaterSeqFrostGrenzwert, 9);
    }

    [Fact]
    public void Detailkarte_Frost_WiderspruchAusAeltererDatei_WirdBenanntUndNichtUeberschrieben()
    {
        var schema = new SchemaViewModel
        {
            WrgEnabled = false,
            FunktionsbeschriebDetails = new FunctionalDescriptionOptions { FrostschutzAusloesetemperatur = "3" },
        };
        schema.Devices.Add(new DeviceViewModel(901, Medium.Zuluft, "Lufterhitzer", 600, 0)
        {
            Typ = ApparatTyp.Lufterhitzer, Width = 40, Height = 40,
        });
        schema.RestoreControlConceptUserValues(new ControlConceptDefinition
        {
            HeaterSequence = new HeaterSequenceDefinition { FrostGrenzwert_C = 5 },
        });
        schema.OnRegeltechnikStateChanged();

        Assert.Equal(5, schema.DerivedControlConcept.HeaterSequence!.FrostGrenzwert_C);
        Assert.Equal("3", schema.FunktionsbeschriebDetails!.FrostschutzAusloesetemperatur);
        Assert.Contains("Frostschutz: Detailkarte 3 °C, Sequenz 5 °C", schema.SollwertKonfliktText);
        // der Beschrieb nennt in jedem Kapitel den Wert der Sequenz
        Assert.Contains("Frostschutz-Auslösetemperatur: 5 °C", Kapitel(schema, "Auslegung"));
    }

    [Fact]
    public void Detailkarte_Frost_OhneFrostschutzDerRegister_StehtNichtInDenAuslegungsdaten()
    {
        var schema = new SchemaViewModel
        {
            WrgEnabled = true,
            FunktionsbeschriebDetails = new FunctionalDescriptionOptions { FrostschutzAusloesetemperatur = "5" },
        };
        schema.OnRegeltechnikStateChanged();

        Assert.DoesNotContain("Frostschutz-Auslösetemperatur", Kapitel(schema, "Auslegung"));
    }

    [Fact]
    public void Detailkarte_Wrg_SchalterGeltenFuerDieSequenzUndUmgekehrt()
    {
        var tab = Tab();
        var o = tab.FunctionalDescription.Options;
        // die Karte zeigt von Anfang an den Stand der Sequenz
        Assert.True(o.WrgDrehzahlregelung);
        Assert.False(o.WrgFeuchterueckgewinnung);

        o.WrgFeuchterueckgewinnung = true;

        Assert.True(tab.Schema.WrgSeqFeuchterueckgewinnung);
        Assert.Contains("Neben Wärme wird auch Feuchte", Kapitel(tab.Schema, "HeatRecovery"));

        tab.Schema.WrgSeqSpuelzone = true;
        Assert.True(o.WrgSpuelzone);

        tab.Schema.WrgSeqFeuchterueckgewinnung = false;
        Assert.False(o.WrgFeuchterueckgewinnung);
    }

    [Fact]
    public void Detailkarte_Wrg_AeltereDatei_GesetzterSchalterBleibtGesetzt()
    {
        // Karte «Feuchterückgewinnung» gesetzt, Sequenz nicht – vor dem Abgleich gespeichert
        var tab = Tab();
        Assert.False(tab.Schema.WrgSeqFeuchterueckgewinnung);

        tab.FunctionalDescription.ApplyFreitextDto(new Lueftungstool.Wpf.Persistence.FunktionsbeschriebFreitextDto
        {
            WrgFeuchterueckgewinnung = true,
        });

        Assert.True(tab.FunctionalDescription.Options.WrgFeuchterueckgewinnung);
        Assert.True(tab.Schema.WrgSeqFeuchterueckgewinnung);
        Assert.Contains("Neben Wärme wird auch Feuchte", Kapitel(tab.Schema, "HeatRecovery"));
    }

    // ── Funktionssequenzen nennen dasselbe wie die Kapitel ───────────────────

    [Fact]
    public void Funktionssequenzen_NennenDieselbenAngabenWieDieKapitel()
    {
        var schema = Anlage(wrg: false, erhitzer: true);
        schema.ReglBrandfall = true;

        schema.SafetySeqNachlaufzeit = 12;
        schema.SafetySeqVorlaufEnabled = true;
        schema.SafetySeqVorlaufzeit = 4;
        schema.SafetySeqFrostGrenzwert = 6.5;
        schema.SafetySeqBrandfallVerzoegerung = 20;
        schema.SafetySeqFreigabeLogik = "Externe Freigabe";

        var text = Kapitel(schema, "Sequenzen");
        Assert.Contains("Freigabeprüfung: externes Freigabesignal aktiv?", text);
        Assert.Contains("Vorlaufzeit 4 min", text);
        Assert.Contains("Nachlaufzeit 12 min", text);
        Assert.Contains($"Grenzwert ({6.5:F1} °C)", text);
        Assert.Contains("Alle Ventilatoren nach 20 s stoppen", text);
        Assert.Equal(Bericht(schema), Ansicht(schema));

        // dieselben Zahlen in den Kapiteln
        Assert.Contains("laufen die Ventilatoren 12 min nach", Kapitel(schema, "StartStop"));
        Assert.Contains($"Frostschutzgrenzwerts von {6.5:F1} °C", Kapitel(schema, "Safety.Frost"));
        Assert.Contains("nach 20 s", Kapitel(schema, "Safety.Fire"));
    }

    [Fact]
    public void Funktionssequenzen_OhneNachlauf_NennenKeinen()
    {
        var schema = Anlage();
        schema.ReglFreigabeNachlauf = true;

        schema.SafetySeqNachlaufEnabled = false;

        Assert.DoesNotContain("Nachlauf", Kapitel(schema, "Sequenzen"));
        Assert.Contains("ohne Nachlauf", Kapitel(schema, "StartStop"));
    }

    [Fact]
    public void Funktionssequenzen_NurWrg_NennenKeinenFrostschutzthermostat()
    {
        // Eine Anlage ohne wasserführendes Register hat keinen Frostschutzthermostat –
        // auch nicht mit eingeschalteter Regelfunktion «Frostschutz-Steuerung».
        var schema = Anlage(wrg: true);
        schema.ReglFrostschutzSteuerung = true;

        var text = Kapitel(schema, "Sequenzen");
        Assert.DoesNotContain("Frostschutzthermostat", text);
        Assert.DoesNotContain("Heizventil", text);
    }

    // ── Öffnen einer Projektdatei ────────────────────────────────────────────

    [Fact]
    public void ProjektdateiOeffnen_AlleSequenzEingaben_StehenWiederImBeschrieb()
    {
        var schema = Anlage(wrg: true, erhitzer: true, kuehler: true, befeuchter: true);
        schema.SelectedWrgTyp = WrgTyp.Plattentauscher;
        schema.FrostLimit_C_text = "2,5";
        schema.ReglBrandfall = true;
        schema.OnRegeltechnikStateChanged();

        schema.WrgSeqPrioritaet = "Parallel";
        schema.WrgSeqSpuelzone = true;
        schema.WrgSeqFreigabeGrenzwert = 15.5;
        schema.HeaterSeqKaskade = true;
        schema.HeaterSeqFrostGrenzwert = 6.5;
        schema.HeaterSeqVorlaufMax = 65;
        schema.CoolerSeqUmschaltpunkt = 23.5;
        schema.CoolerSeqTaupunktGrenzwert = 13.5;
        schema.HumidifierSeqSollwertMin = 35;
        schema.HumidifierSeqHygieneEnabled = true;
        schema.SafetySeqFrostVerzoegerung = 45;
        schema.SafetySeqBrandfallVerzoegerung = 20;
        schema.SafetySeqVorlaufEnabled = true;
        schema.SafetySeqNachlaufzeit = 8;
        schema.OnRegeltechnikStateChanged();

        var vorher = Bericht(schema);
        Assert.Contains($"unter {2.5:F1} °C", vorher);
        Assert.Contains("45 s", vorher);
        Assert.Equal(vorher, Ansicht(schema));

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(schema.ToSchemaDto());

        Assert.Equal(vorher, Bericht(geladen));
        Assert.Equal(vorher, Ansicht(geladen));

        // ein zweites Speichern und Öffnen ändert nichts mehr
        var nochmals = new SchemaViewModel();
        nochmals.ApplySchemaDto(geladen.ToSchemaDto());
        Assert.Equal(vorher, Bericht(nochmals));
    }
}
