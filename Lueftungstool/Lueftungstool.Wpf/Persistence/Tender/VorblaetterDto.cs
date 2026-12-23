using System;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Persistence.Tender;

/// <summary>
/// Persistenz der projektweiten Vorblätter zur Ausschreibung (Vorblätter-Tab im Projekt).
/// Fixe Kapitel werden beim Laden aus <c>VorblattChapterCatalog</c> neu gebaut
/// und die gespeicherten Feldwerte per Key gemappt; eigene Kapitel/Felder werden
/// vollständig aus dem DTO wiederhergestellt.
/// </summary>
public sealed class VorblaetterDto
{
    public List<VorblattKapitelDto> Kapitel { get; set; } = new();
}

public sealed class VorblattKapitelDto
{
    /// <summary>Fixer Katalog-Key (z. B. "vb-apparate") oder "custom:&lt;guid&gt;".</summary>
    public string? Key { get; set; }

    public bool IsFixed { get; set; }

    /// <summary>Kapiteltitel; bei fixen Kapiteln nur informativ (Katalog gewinnt beim Laden).</summary>
    public string? Title { get; set; }

    public bool IsIncluded { get; set; } = true;

    /// <summary>Reihenfolge eigener Kapitel hinter dem fixen Block.</summary>
    public int SortOrder { get; set; }

    public List<VorblattFeldDto> Felder { get; set; } = new();
}

public sealed class VorblattFeldDto
{
    public string? Key { get; set; }

    /// <summary>Anzeige-Label; relevant für eigene Felder und Anlagen-Sektionen (fixe Felder: Katalog gewinnt).</summary>
    public string? Label { get; set; }

    public string? Text { get; set; }

    /// <summary>True, wenn ein Auto-Feld manuell übersteuert wurde.</summary>
    public bool IsManual { get; set; }

    /// <summary>False = Feld ist aus PDF-Export und Vollständigkeit ausgenommen.</summary>
    public bool IsIncluded { get; set; } = true;

    /// <summary>True für vom Nutzer ergänzte Felder.</summary>
    public bool IsCustom { get; set; }

    /// <summary>Mehrzeiligkeit (nur für eigene Felder relevant; fixe Felder: Katalog gewinnt).</summary>
    public bool IsMultiline { get; set; } = true;

    /// <summary>Feld-Reihenfolge innerhalb des Kapitels.</summary>
    public int SortOrder { get; set; }
}

// ── Vorlagen-System (projektübergreifend, %AppData%) ────────────────────────

/// <summary>Datei-Wurzel von <c>vorblatt_vorlagen.json</c>.</summary>
public sealed class VorblattVorlagenFileDto
{
    public int Version { get; set; } = 1;

    public List<VorblattVorlageDto> Vorlagen { get; set; } = new();
}

/// <summary>
/// Eine benannte, projektübergreifende Vorblatt-Vorlage (Struktur + Standardtexte).
/// Anlagen-Sektionen (ANL.*) werden nie in Vorlagen gespeichert.
/// </summary>
public sealed class VorblattVorlageDto
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string? Name { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime ModifiedUtc { get; set; }

    public List<VorblattKapitelDto> Kapitel { get; set; } = new();
}
