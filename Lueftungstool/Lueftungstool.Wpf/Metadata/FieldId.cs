namespace Lueftungstool.Wpf.Metadata;

/// <summary>Unique identifier for a registered field in the central field catalog.</summary>
public enum FieldId
{
    // ── Project-wide fields ──────────────────────────────────────────────────

    /// <summary>Project name / Projektbezeichnung</summary>
    ProjektName,

    /// <summary>Plant location / Anlagenstandort</summary>
    AnlagenStandort,

    /// <summary>Climate station reference / Klimastation</summary>
    KlimaStation,

    /// <summary>Site altitude / Anlagenhöhe</summary>
    AnlagenHoehe,

    // ── Per-Anlage fields ────────────────────────────────────────────────────

    /// <summary>System/plant number / Anlagennummer</summary>
    AnlagenNummer,

    /// <summary>Short system description / Anlagenbezeichnung</summary>
    AnlagenBezeichnung,

    /// <summary>Building zone served by the system / Gebäudebereich</summary>
    GebaeudeBereich,

    // ── Derived fields ───────────────────────────────────────────────────────

    /// <summary>
    /// Design volume flow (derived from rooms × simultaneity factor).
    /// Must not be entered manually; falls back to global input only when no rooms are assigned.
    /// </summary>
    DesignVolumeFlow,
}
