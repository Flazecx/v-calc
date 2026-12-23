namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Functional type of a component in the per-Anlage component registry.
/// </summary>
public enum PlantComponentType
{
    /// <summary>Fan (supply air or exhaust air).</summary>
    Ventilator,

    /// <summary>Air filter.</summary>
    Filter,

    /// <summary>Heat-recovery unit (Wärmerückgewinnung).</summary>
    Waermerueckgewinnung,

    /// <summary>Heating coil (Lufterhitzer).</summary>
    Lufterhitzer,

    /// <summary>Cooling coil (Luftkühler).</summary>
    Luftkuehler,

    /// <summary>Humidifier (Befeuchter).</summary>
    Befeuchter,

    /// <summary>Droplet separator (Tropfenabscheider).</summary>
    Tropfenabscheider,

    /// <summary>Silencer (Schalldämpfer).</summary>
    Schalldaempfer,

    /// <summary>Fire-protection damper (Brandschutzklappe).</summary>
    Brandschutzklappe,

    /// <summary>Control damper or mixing box (Regelklappe / Umluftklappe).</summary>
    Regelklappe,

    /// <summary>Volume flow controller / VAV box (Volumenstromregler).</summary>
    Volumenstromregler,

    /// <summary>Room air outlet or inlet (Luftauslass / Zuluft- or Abluftauslass).</summary>
    Luftauslass,

    /// <summary>Outdoor air grille or weather-protection grille (Aussenluftgitter / Wetterschutzgitter).</summary>
    Aussenluftgitter,

    /// <summary>Rain hood (Regenhut).</summary>
    Regenhut,

    /// <summary>Maintenance / service switch (Revisionsschalter).</summary>
    Revisionsschalter,

    /// <summary>Frost-protection thermostat (Frostschutzthermostat).</summary>
    Frostschutzthermostat,

    /// <summary>Differential pressure sensor (Druckfühler).</summary>
    Druckfuehler,

    /// <summary>Temperature sensor (Temperaturfühler).</summary>
    Temperaturfuehler,

    /// <summary>CO₂ sensor used for demand-controlled ventilation (CO₂-Fühler).</summary>
    Co2Fuehler,

    /// <summary>General device not covered by any specific type.</summary>
    Sonstiges,

    /// <summary>
    /// Smoke detector (Rauchmelder) — e.g. mounted directly at a fire damper for
    /// local tripping instead of a central command from the fire alarm system.
    /// Am Ende angehängt, damit die Persistenz-Werte der bestehenden Typen stabil bleiben.
    /// </summary>
    Rauchmelder,
}
