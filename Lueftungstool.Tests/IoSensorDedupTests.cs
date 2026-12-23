using System.Collections.Generic;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die Zusammenführung doppelter Mess-Fühler:
/// gemeinsamer Zuluft-Fühler über LE/LK, aber getrennt nach Medium und gegen Aussen-/Raumfühler.
/// </summary>
public class IoSensorDedupTests
{
    private static IoEntry Sensor(int deviceId, SensorSubtype subtype, string bezeichnung, string tag) => new()
    {
        Tag = tag,
        Bezeichnung = bezeichnung,
        Kategorie = IoKategorie.Sensor,
        Subtype = subtype,
        SourceDeviceId = deviceId,
        Richtung = IoRichtung.Eingang,
        Signal = IoSignalTyp.Analog,
    };

    // Geräte 1+2 = Zuluft, 3 = Abluft.
    private static Medium? Lookup(int? id) => id switch
    {
        1 or 2 => Medium.Zuluft,
        3 => Medium.Abluft,
        _ => null,
    };

    [Fact]
    public void Merges_SupplyTemp_AcrossLeAndLk_SameMedium()
    {
        var entries = new List<IoEntry>
        {
            Sensor(1, SensorSubtype.Temperature, "Zulufttemperaturfühler", "LE-TE"),
            Sensor(2, SensorSubtype.Temperature, "Zulufttemperaturfühler", "LK-TE"),
        };

        var result = IoListGenerator.MergeDuplicateMeasurementSensors(entries, Lookup);

        Assert.Single(result);
        Assert.Equal("LE-TE", result[0].Tag); // erstes Vorkommen bleibt der gemeinsame Fühler
    }

    [Fact]
    public void Keeps_OutdoorAndRoomSensors_Separate()
    {
        var entries = new List<IoEntry>
        {
            Sensor(1, SensorSubtype.Temperature, "Zulufttemperaturfühler", "LE-TE"),
            Sensor(1, SensorSubtype.Temperature, "Raumtemperaturfühler", "LE-TER"),
            Sensor(1, SensorSubtype.Temperature, "Aussentemperaturfühler", "LE-TEA"),
        };

        var result = IoListGenerator.MergeDuplicateMeasurementSensors(entries, Lookup);

        Assert.Equal(3, result.Count); // andere Bezeichnung → getrennt
    }

    [Fact]
    public void Keeps_DifferentMedia_Separate()
    {
        var entries = new List<IoEntry>
        {
            Sensor(1, SensorSubtype.Temperature, "Zulufttemperaturfühler", "ZUL-TE"),
            Sensor(3, SensorSubtype.Temperature, "Zulufttemperaturfühler", "ABL-TE"),
        };

        var result = IoListGenerator.MergeDuplicateMeasurementSensors(entries, Lookup);

        Assert.Equal(2, result.Count); // gleiche Bezeichnung, aber anderes Medium → getrennt
    }

    [Fact]
    public void DoesNotMerge_NonMeasurementSensors()
    {
        var betrieb1 = new IoEntry { Tag = "V1-XQ", Bezeichnung = "Betriebsmeldung Ventilator", Kategorie = IoKategorie.Sensor, SourceDeviceId = 1, Subtype = null };
        var betrieb2 = new IoEntry { Tag = "V2-XQ", Bezeichnung = "Betriebsmeldung Ventilator", Kategorie = IoKategorie.Sensor, SourceDeviceId = 2, Subtype = null };
        var stau1 = Sensor(1, SensorSubtype.DifferentialPressure, "Staudruckfühler", "V1-PD");
        var stau2 = Sensor(2, SensorSubtype.DifferentialPressure, "Staudruckfühler", "V2-PD");

        var entries = new List<IoEntry> { betrieb1, betrieb2, stau1, stau2 };
        var result = IoListGenerator.MergeDuplicateMeasurementSensors(entries, Lookup);

        Assert.Equal(4, result.Count); // weder Temperatur- noch Feuchte-Messfühler → unverändert
    }

    [Fact]
    public void Renumbers_Sequentially_AfterMerge()
    {
        var entries = new List<IoEntry>
        {
            Sensor(1, SensorSubtype.Temperature, "Zulufttemperaturfühler", "LE-TE"),
            Sensor(2, SensorSubtype.Temperature, "Zulufttemperaturfühler", "LK-TE"),
            Sensor(1, SensorSubtype.Humidity, "Zuluftfeuchtefühler", "B-HEZ"),
        };
        entries[0].Nr = 1; entries[1].Nr = 2; entries[2].Nr = 3;

        var result = IoListGenerator.MergeDuplicateMeasurementSensors(entries, Lookup);

        Assert.Equal(2, result.Count); // Temp gemerged, Feuchte bleibt (anderer Subtype)
        Assert.Equal(1, result[0].Nr);
        Assert.Equal(2, result[1].Nr);
    }
}
