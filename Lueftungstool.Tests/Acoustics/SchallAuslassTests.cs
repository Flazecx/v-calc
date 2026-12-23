using System;
using System.Linq;
using Lueftungstool.Core.Acoustics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Acoustics;

/// <summary>
/// Der gekennzeichnete Auslass: Sein Geräusch entsteht am Auslass und strahlt direkt in den
/// Raum – ohne Mündungsreflexion und je Auslass, nicht aufgeteilt. Der Schall aus dem Kanal
/// wird weiter wie bisher gerechnet. Ohne Kennzeichnung ändert sich kein Ergebnis.
/// </summary>
public class SchallAuslassTests
{
    private static double[] Flach(double wert) => Enumerable.Repeat(wert, SoundMath.OctaveHz.Length).ToArray();

    // ── Rechenkern ───────────────────────────────────────────────────────

    [Fact]
    public void AuslassGeraeusch_Rechenbeispiel()
    {
        // Lw = 50 je Auslass, n = 1, r = 2, Q = 2, A = 20
        //   Raum: 10·log10(2/(4π·2²) + 1·4/20) = 10·log10(0.2398) = −6.20 dB
        //   Lp = 50 − 6.20 = 43.80 dB
        var lp = RoomAcoustics.SoundPressureFromOutletNoise(Flach(50), 1, 2, 2, 20);
        Assert.All(lp, v => Assert.Equal(43.80, v, 2));
    }

    [Fact]
    public void AuslassGeraeusch_MehrAuslaesse_HebenDasDiffusfeld()
    {
        // n = 4: 10·log10(2/(4π·2²) + 4·4/20) = 10·log10(0.8398) = −0.76 dB → 49.24 dB
        var lp = RoomAcoustics.SoundPressureFromOutletNoise(Flach(50), 4, 2, 2, 20);
        Assert.All(lp, v => Assert.Equal(49.24, v, 2));
    }

    [Fact]
    public void AuslassGeraeusch_KeinPegel_BleibtKeinPegel()
    {
        var lp = RoomAcoustics.SoundPressureFromOutletNoise(Flach(double.NegativeInfinity), 2, 2, 2, 20);
        Assert.All(lp, v => Assert.True(double.IsNegativeInfinity(v)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void AuslassGeraeusch_OhneMuendungsreflexionUndOhneAufteilung(int n)
    {
        // Gleiche Schallleistung, einmal aus dem Kanal und einmal am Auslass erzeugt: Der
        // Unterschied ist genau die Mündungsreflexion und die Aufteilung auf die Auslässe.
        const double d = 0.16, r = 2, q = 2, a = 15;
        var kanal = RoomAcoustics.SoundPressureFromPower(Flach(60), n, d, r, q, a);
        var auslass = RoomAcoustics.SoundPressureFromOutletNoise(Flach(60), n, r, q, a);
        var reflexion = RoomAcoustics.EndReflectionLoss(d, q);

        for (int i = 0; i < kanal.Length; i++)
            Assert.Equal(reflexion[i] + 10.0 * Math.Log10(n), auslass[i] - kanal[i], 9);
    }

    [Fact]
    public void Referenzraum_OhneAuslass_RechnetWieBisher()
    {
        var lw = Flach(55);
        var raum = RoomAcoustics.ReferenceRoom(lw, 60, 0.15, 2, 0.16, 2.0, 2.0);
        var a = RoomAcoustics.AbsorptionFromVolume(60, 0.15);
        var lp = RoomAcoustics.SoundPressureFromPower(lw, 2, 0.16, 2.0, 2.0, a);

        Assert.Equal(lp, raum.LpOctave);
        Assert.Equal(SoundMath.AWeightedTotal(lp), raum.Lp_A_dBA, 9);
        Assert.True(double.IsNaN(raum.LpKanal_A_dBA));
        Assert.True(double.IsNaN(raum.LpAuslass_A_dBA));
    }

    [Fact]
    public void Referenzraum_MitAuslass_AddiertBeideAnteile()
    {
        var kanalLw = Flach(55);
        var auslassLw = Flach(40);
        var raum = RoomAcoustics.ReferenceRoom(kanalLw, 60, 0.15, 2, 0.16, 2.0, 2.0, auslassLw);

        var a = RoomAcoustics.AbsorptionFromVolume(60, 0.15);
        var kanal = RoomAcoustics.SoundPressureFromPower(kanalLw, 2, 0.16, 2.0, 2.0, a);
        var auslass = RoomAcoustics.SoundPressureFromOutletNoise(auslassLw, 2, 2.0, 2.0, a);

        for (int i = 0; i < kanal.Length; i++)
        {
            var summe = 10.0 * Math.Log10(Math.Pow(10, kanal[i] / 10.0) + Math.Pow(10, auslass[i] / 10.0));
            Assert.Equal(summe, raum.LpOctave[i], 9);
        }
        Assert.Equal(SoundMath.AWeightedTotal(kanal), raum.LpKanal_A_dBA, 9);
        Assert.Equal(SoundMath.AWeightedTotal(auslass), raum.LpAuslass_A_dBA, 9);
        Assert.True(raum.Lp_A_dBA > raum.LpKanal_A_dBA);
        Assert.True(raum.Lp_A_dBA > raum.LpAuslass_A_dBA);
    }

    [Fact]
    public void Referenzraum_MitAuslass_OhneKanalschall_IstNurDerAuslass()
    {
        var raum = RoomAcoustics.ReferenceRoom(Flach(double.NegativeInfinity), 60, 0.15, 3, 0.16, 2.0, 2.0, Flach(42));
        var a = RoomAcoustics.AbsorptionFromVolume(60, 0.15);
        var auslass = RoomAcoustics.SoundPressureFromOutletNoise(Flach(42), 3, 2.0, 2.0, a);

        for (int i = 0; i < auslass.Length; i++)
            Assert.Equal(auslass[i], raum.LpOctave[i], 9);
        Assert.Equal(raum.LpAuslass_A_dBA, raum.Lp_A_dBA, 9);
    }

    // ── Schall-Tab ───────────────────────────────────────────────────────

    /// <summary>Fügt eine Zusatzzeile mit Quelle (Lw) im Strang ein.</summary>
    private static DeviceViewModel Quelle(SchemaViewModel vm, string strang, double lw, string name)
    {
        vm.SelectedSoundMedium = strang;
        vm.AddManualSoundRowCommand.Execute(null);
        var dev = vm.ManualSoundDevices.Last();
        dev.Name = name;
        foreach (var hz in SoundMath.OctaveHz)
            dev.Params[$"lw_{hz}"] = lw.ToString(System.Globalization.CultureInfo.InvariantCulture);
        dev.NotifyParamsChanged();
        return dev;
    }

    /// <summary>Fügt eine Zusatzzeile mit Dämpfung (IL) und Eigengeräusch im Strang ein.</summary>
    private static DeviceViewModel DaempferMitEigengeraeusch(SchemaViewModel vm, string strang, double il, double lwe, string name)
    {
        vm.SelectedSoundMedium = strang;
        vm.AddManualSoundRowCommand.Execute(null);
        var dev = vm.ManualSoundDevices.Last();
        dev.Name = name;
        dev.SoundMode = SchallBeitragTyp.Daempfung;
        dev.SoundHasEigen = true;
        foreach (var hz in SoundMath.OctaveHz)
        {
            dev.Params[$"il_{hz}"] = il.ToString(System.Globalization.CultureInfo.InvariantCulture);
            dev.Params[$"lwe_{hz}"] = lwe.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        dev.NotifyParamsChanged();
        return dev;
    }

    private static double Erwartet(SchemaViewModel vm, double[] kanal, double[]? auslassJeStueck) =>
        RoomAcoustics.ReferenceRoom(kanal, vm.RefRoomVolume_m3, vm.RefRoomMeanAlpha, vm.RefRoomOutletCount,
            vm.RefRoomOutletDiameter_mm / 1000.0, vm.RefRoomDistance_m, vm.RefRoomDirectivityQ, auslassJeStueck).Lp_A_dBA;

    [Fact]
    public void OhneKennzeichnung_AendertSichNichts()
    {
        var vm = new SchemaViewModel();
        var q = Quelle(vm, "ZUL", 60, "Auslass");
        var vorher = vm.RefRoomLpA;

        Assert.Equal(Erwartet(vm, Flach(60), null), vorher, 9);

        q.SoundIstAuslass = true;
        Assert.NotEqual(vorher, vm.RefRoomLpA);

        q.SoundIstAuslass = false;
        Assert.Equal(vorher, vm.RefRoomLpA, 9);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Kennzeichnung_GeraeuschStrahltDirektInDenRaum(int auslaesseImRaum)
    {
        var vm = new SchemaViewModel { RefRoomOutletCount = auslaesseImRaum };
        var q = Quelle(vm, "ZUL", 60, "Auslass");
        var ohne = vm.RefRoomLpA;

        q.SoundIstAuslass = true;

        Assert.Equal(Erwartet(vm, Flach(double.NegativeInfinity), Flach(60)), vm.RefRoomLpA, 9);
        // Keine Mündungsreflexion, keine Aufteilung: lauter als dieselbe Leistung aus dem Kanal.
        Assert.True(vm.RefRoomLpA > ohne);
    }

    [Fact]
    public void Kennzeichnung_DaempfungDesAuslassesWirktWeiterAufDenKanalschall()
    {
        var vm = new SchemaViewModel { RefRoomOutletCount = 2 };
        Quelle(vm, "ZUL", 70, "Ventilator");
        var auslass = DaempferMitEigengeraeusch(vm, "ZUL", il: 10, lwe: 40, "Auslass");

        auslass.SoundIstAuslass = true;

        // Kanal: 70 − 10 = 60 dB je Band; dazu das Geräusch des Auslasses mit 40 dB je Stück.
        Assert.Equal(Erwartet(vm, Flach(60), Flach(40)), vm.RefRoomLpA, 9);
    }

    [Fact]
    public void Kennzeichnung_StueckzahlDerZeile_ZaehltNichtFuerDenRaum()
    {
        var vm = new SchemaViewModel { RefRoomOutletCount = 2 };
        var q = Quelle(vm, "ZUL", 55, "Auslass");
        q.SoundIstAuslass = true;
        var einStueck = vm.RefRoomLpA;

        q.SoundCount = 4;

        // Für den Raum zählen die Auslässe des Referenzraums, nicht die Stückzahl der Zeile.
        Assert.Equal(einStueck, vm.RefRoomLpA, 9);
        Assert.Contains("nicht die Stückzahl 4", vm.RefRoomAuslassText);
    }

    [Fact]
    public void JeStrang_GibtEsNurEinenAuslass()
    {
        var vm = new SchemaViewModel();
        var erster = Quelle(vm, "ZUL", 50, "Auslass 1");
        var zweiter = Quelle(vm, "ZUL", 50, "Auslass 2");

        erster.SoundIstAuslass = true;
        zweiter.SoundIstAuslass = true;

        Assert.False(erster.SoundIstAuslass);
        Assert.True(zweiter.SoundIstAuslass);
    }

    [Fact]
    public void AndererStrang_BehaeltSeinenAuslass()
    {
        var vm = new SchemaViewModel();
        var zuluft = Quelle(vm, "ZUL", 50, "Auslass Zuluft");
        var abluft = Quelle(vm, "ABL", 45, "Einlass Abluft");

        zuluft.SoundIstAuslass = true;
        abluft.SoundIstAuslass = true;

        Assert.True(zuluft.SoundIstAuslass);
        Assert.True(abluft.SoundIstAuslass);

        // Beide Stränge münden im Raum: energetische Summe beider Auslässe.
        var zul = RoomAcoustics.ReferenceRoom(Flach(double.NegativeInfinity), vm.RefRoomVolume_m3, vm.RefRoomMeanAlpha,
            vm.RefRoomOutletCount, vm.RefRoomOutletDiameter_mm / 1000.0, vm.RefRoomDistance_m, vm.RefRoomDirectivityQ, Flach(50));
        var abl = RoomAcoustics.ReferenceRoom(Flach(double.NegativeInfinity), vm.RefRoomVolume_m3, vm.RefRoomMeanAlpha,
            vm.RefRoomOutletCount, vm.RefRoomOutletDiameter_mm / 1000.0, vm.RefRoomDistance_m, vm.RefRoomDirectivityQ, Flach(45));
        var summe = SoundMath.AWeightedTotal(SoundMath.AddSpectrum(zul.LpOctave, abl.LpOctave));
        Assert.Equal(summe, vm.RefRoomLpA, 9);
    }

    [Fact]
    public void AusgeschalteteZeile_ZaehltNichtAlsAuslass()
    {
        var vm = new SchemaViewModel();
        var q = Quelle(vm, "ZUL", 60, "Auslass");
        q.SoundIstAuslass = true;

        q.IncludeSound = false;

        Assert.Contains("Zuluft: kein Auslass gekennzeichnet", vm.RefRoomAuslassText);
    }

    [Fact]
    public void Hinweis_OhneKennzeichnung_SagtWieGerechnetWird()
    {
        var vm = new SchemaViewModel();

        Assert.Contains("Zuluft: kein Auslass gekennzeichnet", vm.RefRoomAuslassText);
        Assert.Contains("Abluft: kein Auslass gekennzeichnet", vm.RefRoomAuslassText);
    }

    [Fact]
    public void Hinweis_NenntDenAuslass()
    {
        var vm = new SchemaViewModel();
        var q = Quelle(vm, "ZUL", 60, "Drallauslass");

        q.SoundIstAuslass = true;

        Assert.Contains("Zuluft: Auslass «Drallauslass»", vm.RefRoomAuslassText);
        Assert.Contains("direkt in den Raum", vm.RefRoomAuslassText);
        Assert.DoesNotContain("nicht das letzte Bauteil", vm.RefRoomAuslassText);
    }

    [Fact]
    public void Hinweis_AuslassNichtAmEndeDesStrangs_WirdGemeldet()
    {
        var vm = new SchemaViewModel();
        var auslass = Quelle(vm, "ZUL", 60, "Auslass");
        Quelle(vm, "ZUL", 50, "Klappe danach");

        auslass.SoundIstAuslass = true;

        Assert.Contains("nicht das letzte Bauteil", vm.RefRoomAuslassText);
    }

    [Fact]
    public void Hinweis_AuslassOhneGeraeusch_SagtDassSichNichtsAendert()
    {
        var vm = new SchemaViewModel();
        Quelle(vm, "ZUL", 60, "Ventilator");
        vm.AddManualSoundRowCommand.Execute(null);
        var nurDaempfer = vm.ManualSoundDevices.Last();
        nurDaempfer.Name = "Gitter";
        nurDaempfer.SoundMode = SchallBeitragTyp.Daempfung;
        var vorher = vm.RefRoomLpA;

        nurDaempfer.SoundIstAuslass = true;

        Assert.Contains("weder Quelle noch Eigengeräusch", vm.RefRoomAuslassText);
        Assert.Equal(vorher, vm.RefRoomLpA, 9);
    }

    [Fact]
    public void SpeichernUndLaden_BehaeltDieKennzeichnungUndDasErgebnis()
    {
        var vm = new SchemaViewModel { RefRoomOutletCount = 3 };
        Quelle(vm, "ZUL", 70, "Ventilator");
        var auslass = DaempferMitEigengeraeusch(vm, "ZUL", il: 8, lwe: 38, "Auslass");
        auslass.SoundIstAuslass = true;

        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(vm.ToSchemaDto());

        Assert.True(vm2.ManualSoundDevices.Single(d => d.Name == "Auslass").SoundIstAuslass);
        Assert.False(vm2.ManualSoundDevices.Single(d => d.Name == "Ventilator").SoundIstAuslass);
        Assert.Equal(vm.RefRoomLpA, vm2.RefRoomLpA, 9);
    }

    [Fact]
    public void Bericht_NenntDieRechenweiseJeStrang()
    {
        var vm = new SchemaViewModel();
        var q = Quelle(vm, "ZUL", 60, "Drallauslass");
        q.SoundIstAuslass = true;

        var raum = vm.BuildSoundReportSnapshot().Room;

        Assert.NotNull(raum);
        Assert.Contains("Zuluft: Auslass «Drallauslass»", raum!.AuslassHinweis);
        Assert.Contains("Abluft: kein Auslass gekennzeichnet", raum.AuslassHinweis);
        Assert.Equal(vm.RefRoomLpA, raum.Lp_A_dBA, 9);
    }

    [Theory]
    [InlineData("ZUL", true)]
    [InlineData("ABL", true)]
    [InlineData("AUL", false)]
    [InlineData("FOL", false)]
    public void Haekchen_GibtEsNurInDenStraengenDieImRaumMuenden(string strang, bool erwartet)
    {
        var vm = new SchemaViewModel();
        var q = Quelle(vm, strang, 50, "Zeile");

        var zeile = vm.SoundRows.Single(r => ReferenceEquals(r.Device, q) && r.IsPrimary);
        Assert.Equal(erwartet, zeile.ShowAuslass);
        Assert.All(vm.SoundRows.Where(r => r.IsGlobal), r => Assert.False(r.ShowAuslass));
    }

    [Fact]
    public void AuslassInAussenluft_AendertDenRaumNicht()
    {
        var vm = new SchemaViewModel();
        Quelle(vm, "ZUL", 60, "Zuluft");
        var aussen = Quelle(vm, "AUL", 80, "Wetterschutzgitter");
        var vorher = vm.RefRoomLpA;

        aussen.SoundIstAuslass = true;

        Assert.Equal(vorher, vm.RefRoomLpA, 9);
    }
}
