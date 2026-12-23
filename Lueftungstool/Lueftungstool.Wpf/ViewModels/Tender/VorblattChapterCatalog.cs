using Lueftungstool.Wpf.Settings;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.Tender;

/// <summary>
/// Statische Factory für den festen Kapitelsatz der projektweiten Vorblätter
/// (übliche Gliederung eines Submissions-Vorblatts, BKP 244).
/// <para>
/// Die Keys sind Persistenz-Verträge: beim Laden werden fixe Kapitel aus diesem
/// Katalog neu gebaut und gespeicherte Werte per Key gemappt — Labels und
/// Platzhalter können sich also im Code weiterentwickeln, ohne Datei-Migration.
/// Bewusst keine Norminhalte: alle Felder sind Freitext, Texte kommen aus dem
/// projektübergreifenden Vorlagen-System des Anwenders.
/// </para>
/// </summary>
public static class VorblattChapterCatalog
{
    /// <summary>Feld-Key des Textfelds eigener Kapitel.</summary>
    public const string CustomBodyKey = "CUSTOM.Body";

    /// <summary>Key-Präfix der automatisch verwalteten Anlagen-Sektionen (Kap. Anlage-/Funktionsbeschrieb).</summary>
    public const string AnlagenFieldPrefix = "ANL.";

    /// <summary>Gruppen-Schlüssel/-Titel der Vorbedingungen.</summary>
    public const string VorbedingungenGroupKey = "vorbedingungen";
    public const string VorbedingungenGroupTitle = "Vorbedingungen für Ausschreibung";

    /// <summary>
    /// Fixe BKP-Unterpositionen der Kostenzusammenstellung (ohne ".4").
    /// </summary>
    public static readonly IReadOnlyList<string> KostenSubpositionen = new[]
    {
        ".0 Apparate", ".1 Leitungen", ".2 Armaturen, Instrumente",
        ".3 Regelung", ".5 Transport, Montage", ".6 Dämmungen"
    };

    /// <summary>Keys des festen Kapitelsatzes in Anzeige-Reihenfolge.</summary>
    public static readonly IReadOnlyList<string> FixedChapterKeys = new[]
    {
        "titelblatt",
        "vb-fachingenieur", "vb-unternehmer", "vb-kommerziell", "vb-abgrenzung",
        "vb-apparate", "vb-kanaele", "vb-armaturen", "vb-transport",
        "vb-isolierungen", "vb-ausfuehrung",
        "adressverzeichnis", "grundlagen", "uebersicht",
        "anlagenbeschriebe", "kosten"
    };

    /// <summary>Erzeugt ein neues eigenes Kapitel (Titel + ein Multiline-Inhaltsfeld).</summary>
    public static VorblattKapitelVm CreateCustomChapter(string? key = null, string title = "Neues Kapitel")
        => new(
            key ?? $"custom:{Guid.NewGuid():N}",
            title,
            isFixed: false,
            new VorblattFieldVm(CustomBodyKey, "Inhalt",
                placeholder: "Freier Vorblatt-Text für dieses Kapitel …",
                isMultiline: true));

    /// <summary>Erzeugt ein neues eigenes Feld (Anpassen-Modus: "+ Feld").</summary>
    public static VorblattFieldVm CreateCustomField(string? key = null, string label = "Neues Feld")
        => new(
            key ?? $"customfield:{Guid.NewGuid():N}",
            label,
            placeholder: "Freitext …",
            isMultiline: true)
        { IsCustom = true };

    /// <summary>
    /// Baut den festen Kapitelsatz. Titelblatt-Auto-Felder lesen live aus
    /// <paramref name="projektInfo"/> und <paramref name="settings"/>;
    /// Provider liefern fertig formatierte Strings ("–" bei fehlendem Wert).
    /// </summary>
    public static List<VorblattKapitelVm> CreateFixedChapters(
        AnlagenInfoViewModel projektInfo,
        Func<AppSettings> settings)
    {
        static string OrDash(string? s) => string.IsNullOrWhiteSpace(s) ? "–" : s.Trim();

        static string JoinLines(params string?[] parts)
        {
            var lines = parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()).ToList();
            return lines.Count == 0 ? "–" : string.Join(Environment.NewLine, lines);
        }

        string DatumProvider()
        {
            var rev = projektInfo.Revisionen?
                .LastOrDefault(r => !string.IsNullOrWhiteSpace(r.Datum));
            return rev != null ? rev.Datum!.Trim() : DateTime.Today.ToString("dd.MM.yyyy");
        }

        static VorblattFieldVm Ml(string key, string label, string placeholder = "")
            => new(key, label, placeholder, isMultiline: true);

        var chapters = new List<VorblattKapitelVm>
        {
            // ── Titelblatt ──────────────────────────────────────────────────
            new("titelblatt", "Titelblatt", isFixed: true,
                new VorblattFieldVm("TB.Projekt", "Projekt / Bauvorhaben",
                    autoProvider: () => OrDash(projektInfo.ProjektName)),
                new VorblattFieldVm("TB.Angebot", "Angebotstitel",
                    placeholder: "z.B. ANGEBOT Lüftung",
                    initialText: "ANGEBOT Lüftung"),
                new VorblattFieldVm("TB.Bkp", "BKP / Gewerk",
                    placeholder: "z.B. BKP 244 Lüftungsanlagen",
                    initialText: "BKP 244 Lüftungsanlagen"),
                new VorblattFieldVm("TB.Objekt", "OBJEKT (Adresse)",
                    placeholder: "Objektname und Adresse",
                    isMultiline: true,
                    autoProvider: () => JoinLines(projektInfo.AnlagenStandort, projektInfo.Plz)),
                Ml("TB.Bauherrschaft", "BAUHERRSCHAFT", "Name und Adresse der Bauherrschaft"),
                Ml("TB.Architekt", "ARCHITEKT", "Name und Adresse des Architekten"),
                new VorblattFieldVm("TB.Fachingenieur", "FACHINGENIEUR Lüftung",
                    isMultiline: true,
                    autoProvider: () =>
                    {
                        var s = settings();
                        return JoinLines(s.FirmaName, s.Adresse, s.Phone, s.Email);
                    }),
                new VorblattFieldVm("TB.Sachbearbeiter", "Sachbearbeiter",
                    autoProvider: () => OrDash(projektInfo.Sachbearbeiter)),
                new VorblattFieldVm("TB.Datum", "Datum / Stand",
                    autoProvider: DatumProvider)),

            // ── Gruppe: Vorbedingungen für Ausschreibung ────────────────────
            VbStart("vb-fachingenieur", "Bedingungen des Fachingenieurs",
                Ml("VBF.Grundlagen", "Grundlagen"),
                Ml("VBF.Objektbedingungen", "Besondere objektbezogene Bedingungen und Angaben")),

            Vb("vb-unternehmer", "Angaben des Unternehmers",
                Ml("VBU.Allgemein", "Allgemeine Angaben"),
                Ml("VBU.Versicherung", "Versicherung"),
                Ml("VBU.Mitarbeiter", "Anzahl einsetzbare Mitarbeiter"),
                Ml("VBU.Regieansaetze", "Regiearbeiten / Regieansätze"),
                Ml("VBU.Zuschlaege", "Zuschlag auf Stundenansätze"),
                Ml("VBU.Konditionen", "Konditionen Regiearbeit")),

            Vb("vb-kommerziell", "Kommerzielle Bedingungen",
                Ml("VBK.Preise", "Preise"),
                Ml("VBK.Rechtsverhaeltnisse", "Rechtsverhältnisse"),
                Ml("VBK.Unterakkordanten", "Unterakkordanten (Subunternehmen)"),
                Ml("VBK.Garantie", "Garantie- und Gewährleistungsbestimmungen"),
                Ml("VBK.Arbeitssicherheit", "Arbeitsbedingungen / Arbeitssicherheit / Gesundheitsschutz")),

            Vb("vb-abgrenzung", "Leistungsabgrenzung Architekt / Ingenieur / Unternehmer",
                Ml("VBA.Leistungen", "Leistungen des Ingenieurs und des Unternehmers"),
                Ml("VBA.Materialwahl", "Materialwahl und Variantenvorschlag / Unternehmervariante")),

            Vb("vb-apparate", "Apparate",
                Ml("VAP.Gehaeuse", "Apparate und Gehäuse"),
                Ml("VAP.Klappenteil", "Klappenteil"),
                Ml("VAP.Filterteil", "Filterteil"),
                Ml("VAP.Erhitzerteil", "Lufterhitzerteil für Kreislaufverbundsystem WRG"),
                Ml("VAP.Kuehlerteil", "Luftkühlerteil"),
                Ml("VAP.Ventilatorteil", "Ventilatorteil"),
                Ml("VAP.Radialventilatoren", "Radialventilatoren"),
                Ml("VAP.Elektromotoren", "Elektromotoren")),

            Vb("vb-kanaele", "Kanäle und Rohrleitungen",
                Ml("VKR.Allgemein", "Luftkanäle und Rohre allgemein"),
                Ml("VKR.Kanaele", "Kanäle"),
                Ml("VKR.Rohre", "Rohre und Rohrformstücke"),
                Ml("VKR.Durchfuehrungen", "Durchführungen"),
                Ml("VKR.Aufhaengungen", "Aufhängungen")),

            Vb("vb-armaturen", "Armaturen und Instrumente",
                Ml("VAI.Wetterschutzgitter", "Wetterschutzgitter"),
                Ml("VAI.Luftfilter", "Luftfilter"),
                Ml("VAI.Gliederklappe", "Gliederklappe"),
                Ml("VAI.Einstellklappen", "Einstellklappen"),
                Ml("VAI.Zuluftgitter", "Zuluftgitter"),
                Ml("VAI.Deckenauslass", "Deckenluftauslass"),
                Ml("VAI.Lineardiffusor", "Lineardeckendiffusor"),
                Ml("VAI.Schlitzauslass", "Schlitzauslass"),
                Ml("VAI.Sichtschutzgitter", "Sichtschutzgitter"),
                Ml("VAI.Abluftgitter", "Abluftgitter"),
                Ml("VAI.Entlueftungsventil", "Entlüftungsventil"),
                Ml("VAI.Schalldaempfer", "Schalldämpfer"),
                Ml("VAI.FlexSchalldaempfer", "Flexibler Schalldämpfer"),
                Ml("VAI.Ablufthauben", "Ablufthauben"),
                Ml("VAI.Regenhut", "Regenhut"),
                Ml("VAI.Kontrolldeckel", "Kontrolldeckel"),
                Ml("VAI.Messloecher", "Messlöcher"),
                Ml("VAI.Thermometer", "Thermometer"),
                Ml("VAI.Schilder", "Bezeichnungsschilder"),
                Ml("VAI.Farbpfeile", "Farbpfeile")),

            Vb("vb-transport", "Transport, Montage, Inbetriebsetzung",
                Ml("VTM.Transport", "Transport"),
                Ml("VTM.Montage", "Montage"),
                Ml("VTM.Bausitzungen", "Bausitzungen"),
                Ml("VTM.Sicherheit", "Sicherheit"),
                Ml("VTM.Inbetriebsetzung", "Inbetriebsetzung, Abnahmen, Revisionsunterlagen"),
                Ml("VTM.Regieanteil", "Regieanteil")),

            Vb("vb-isolierungen", "Isolierungen",
                Ml("VIS.Allgemein", "Allgemeines"),
                Ml("VIS.Ausfuehrung1", "Ausführung 1"),
                Ml("VIS.Ausfuehrung2", "Ausführung 2"),
                Ml("VIS.Ausfuehrung3", "Ausführung 3")),

            Vb("vb-ausfuehrung", "Ausführung",
                Ml("VAU.Instruktion", "Instruktion / Schulung"),
                Ml("VAU.Dokumentation", "Dokumentation")),

            // ── Eigenständige Kapitel ───────────────────────────────────────
            new("adressverzeichnis", "Adressverzeichnis", isFixed: true,
                Ml("ADR.Body", "Adressen",
                    "Bauherrschaft, Architekt, Fachplaner, Bauleitung … je Zeile eine Adresse")),

            new("grundlagen", "Grundlagen Lüftung", isFixed: true,
                Ml("GRL.Baubeschrieb", "Baubeschrieb / Objektumfang",
                    "Objekt, Projekt, Teilprojekte …"),
                Ml("GRL.Plangrundlagen", "Plangrundlagen",
                    "z.B. Grundriss EG   Plan-Nr. …   Mst. 1:50   rev. Datum: …"),
                Ml("GRL.Terminplan", "Terminplan")),

            new("uebersicht", "Übersicht der Anlagen", isFixed: true,
                Ml("UEB.Body", "Übersicht",
                    "Kurzbeschrieb je Anlagengruppe (Konzept, Funktion, Aufbau)")),

            new("anlagenbeschriebe", "Anlage- / Funktionsbeschrieb", isFixed: true)
            {
                Art = VorblattKapitelArt.AnlagenBeschriebe
            },

            new("kosten", "Kostenzusammenstellung", isFixed: true,
                Ml("KST.Vorbemerkung", "Vorbemerkung",
                    "Optionaler Einleitungstext vor der Kostenzusammenstellung"))
            {
                Art = VorblattKapitelArt.Kosten
            },
        };

        return chapters;

        static VorblattKapitelVm Vb(string key, string title, params VorblattFieldVm[] fields)
            => new(key, title, isFixed: true, fields)
            {
                GroupKey = VorbedingungenGroupKey,
                GroupTitle = VorbedingungenGroupTitle
            };

        static VorblattKapitelVm VbStart(string key, string title, params VorblattFieldVm[] fields)
            => new(key, title, isFixed: true, fields)
            {
                GroupKey = VorbedingungenGroupKey,
                GroupTitle = VorbedingungenGroupTitle,
                IsGroupStart = true
            };
    }
}
