using Lueftungstool.Wpf.Models;
using System.Text;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Generates a structured, professional German maintenance document for HVAC systems.
/// The builder is purely functional (no side effects) to simplify testing and later
/// PDF / Word export.
/// </summary>
public static class MaintenanceDocumentBuilder
{
    // ── Public entry point ────────────────────────────────────────────────

    /// <summary>
    /// Generates a <see cref="MaintenanceDocumentResult"/> from
    /// the supplied project data and list of selected devices.
    /// </summary>
    public static MaintenanceDocumentResult Build(
        string projektName,
        string anlagenNummer,
        string anlagenBezeichnung,
        string standort,
        string gebaeudeBereich,
        string wartungsIntervall,
        string verantwortlicheStelle,
        string datumRevisionsstand,
        IEnumerable<MaintenanceDeviceSelection> selectedDevices)
    {
        var sections = new List<MaintenanceDocumentSection>();
        var sb = new StringBuilder();

        // ── Section 1 – Document header ───────────────────────────────────
        var headerSection = BuildHeader(
            projektName, anlagenNummer, anlagenBezeichnung,
            standort, gebaeudeBereich, wartungsIntervall,
            verantwortlicheStelle, datumRevisionsstand);
        sections.Add(headerSection);
        AppendSection(sb, headerSection);

        // ── Section 2 – General safety notes ─────────────────────────────
        var safetySection = BuildGeneralSafety();
        sections.Add(safetySection);
        AppendSection(sb, safetySection);

        // ── Section 3 – Per-device maintenance blocks ─────────────────────
        var deviceList = selectedDevices.ToList();
        if (deviceList.Count > 0)
        {
            sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            sb.AppendLine("3.  APPARATESPEZIFISCHE WARTUNGSPOSITIONEN");
            sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            sb.AppendLine();

            int idx = 1;
            foreach (var device in deviceList)
            {
                var deviceSection = BuildDeviceSection(device, idx++);
                sections.Add(deviceSection);
                AppendSection(sb, deviceSection);
            }
        }

        // ── Section 4 – Sign-off / release ───────────────────────────────
        var signOffSection = BuildSignOff();
        sections.Add(signOffSection);
        AppendSection(sb, signOffSection);

        return new MaintenanceDocumentResult
        {
            FullText = sb.ToString().TrimEnd(),
            Sections = sections.AsReadOnly()
        };
    }

    // ── Section builders ─────────────────────────────────────────────────

    private static MaintenanceDocumentSection BuildHeader(
        string projektName, string anlagenNummer, string anlagenBezeichnung,
        string standort, string gebaeudeBereich, string wartungsIntervall,
        string verantwortlicheStelle, string datumRevisionsstand)
    {
        var items = new List<string>
        {
            $"Projektname:           {projektName}",
            $"Anlagennummer:         {anlagenNummer}",
            $"Anlagenbezeichnung:    {anlagenBezeichnung}",
            $"Standort:              {standort}",
            $"Gebäudebereich:        {gebaeudeBereich}",
            $"Wartungsintervall:     {wartungsIntervall}",
            $"Verantwortliche Stelle:{verantwortlicheStelle}",
            $"Datum / Revisionsstand:{datumRevisionsstand}",
        };

        return new MaintenanceDocumentSection
        {
            Title = "WARTUNGSDOKUMENT LÜFTUNGSANLAGE",
            Items = items.AsReadOnly()
        };
    }

    /// <summary>Allgemeine Hinweise; derselbe Text steht in der Vorschau und im PDF-Bericht.</summary>
    internal static readonly IReadOnlyList<string> AllgemeineHinweise =
        new[]
        {
            "Vor Beginn jeder Wartungsarbeit ist die Anlage sicherheitsmässig ausser Betrieb zu setzen.",
            "Spannungsfreiheit sicherstellen und gegen Wiedereinschalten sichern (LOTO-Verfahren).",
            "Bewegliche Teile (Laufräder, Klappen, Antriebe) sichern und auf Stillstand prüfen.",
            "Hygienische Anforderungen an raumlufttechnische Anlagen einhalten.",
            "Persönliche Schutzausrüstung (PSA) tragen: Atemschutz, Handschuhe, Schutzbrille.",
            "Sichtprüfung auf Verschmutzung, Korrosion, Undichtheit und mechanische Schäden.",
            "Protokollierung aller ausgeführten Arbeiten und festgestellten Mängel.",
            "Mängel, die die Betriebssicherheit beeinträchtigen, unverzüglich beheben oder melden.",
        };

    private static MaintenanceDocumentSection BuildGeneralSafety() => new()
    {
        Title = "2.  ALLGEMEINE SICHERHEITS- UND ARBEITSHINWEISE",
        Items = AllgemeineHinweise
    };

    private static MaintenanceDocumentSection BuildDeviceSection(
        MaintenanceDeviceSelection device, int index)
    {
        var items = new List<string>();

        // Header lines for this device
        if (!string.IsNullOrWhiteSpace(device.Bezeichnung))
            items.Add($"Bezeichnung:      {device.Bezeichnung}");
        if (!string.IsNullOrWhiteSpace(device.Einbauort))
            items.Add($"Einbauort:        {device.Einbauort}");
        if (!string.IsNullOrWhiteSpace(device.Medium))
            items.Add($"Luftstrang:       {device.Medium}");

        items.Add(string.Empty);
        items.Add("Wartungsarbeiten:");

        // Type-specific maintenance items
        var typeItems = GetMaintenanceItems(device);
        items.AddRange(typeItems.Select(i => $"  • {i}"));

        // Recommended interval
        items.Add(string.Empty);
        items.Add($"Empfohlener Wartungsintervall: {GetRecommendedInterval(device.Typ)}");

        // Measurement / check points
        var measurePoints = GetMeasurePoints(device);
        if (measurePoints.Count > 0)
        {
            items.Add(string.Empty);
            items.Add("Mess- / Prüfpunkte:");
            items.AddRange(measurePoints.Select(m => $"  • {m}"));
        }

        // Type-specific additional info
        AddTypeSpecificInfo(items, device);

        // Safety notes
        var safetyNotes = GetSafetyNotes(device);
        if (safetyNotes.Count > 0)
        {
            items.Add(string.Empty);
            items.Add("Sicherheitshinweise:");
            items.AddRange(safetyNotes.Select(s => $"  ⚠ {s}"));
        }

        items.Add(string.Empty);
        items.Add("Bemerkungen:      _______________________________________________");
        items.Add("                  _______________________________________________");

        return new MaintenanceDocumentSection
        {
            Title = $"3.{index}  {device.TypLabel.ToUpperInvariant()} – {device.Name}",
            Items = items.AsReadOnly()
        };
    }

    private static MaintenanceDocumentSection BuildSignOff()
    {
        var items = new List<string>
        {
            "Arbeiten ausgeführt durch:  ________________________________",
            "Firma / Abteilung:          ________________________________",
            "Datum der Ausführung:       ________________________________",
            "Nächster Wartungstermin:    ________________________________",
            string.Empty,
            "Festgestellte Mängel:",
            "  ___________________________________________________________",
            "  ___________________________________________________________",
            string.Empty,
            "Bemerkungen:",
            "  ___________________________________________________________",
            "  ___________________________________________________________",
            string.Empty,
            "Unterschrift / Freigabe:    ________________________________",
            "Datum Freigabe:             ________________________________",
        };

        return new MaintenanceDocumentSection
        {
            Title = "4.  ABSCHLUSS / FREIGABE",
            Items = items.AsReadOnly()
        };
    }

    // ── Device-type maintenance content ──────────────────────────────────

    internal static IReadOnlyList<string> GetMaintenanceItems(
        MaintenanceDeviceSelection device)
    {
        return device.Typ switch
        {
            ApparatTyp.Filter => GetFilterItems(device),
            ApparatTyp.Ventilator => GetVentilatorItems(device),
            ApparatTyp.Lufterhitzer => GetLufterhitzerItems(device),
            ApparatTyp.Luftkuehler => GetLuftkuehlerItems(device),
            ApparatTyp.Befeuchter => GetBefeuchterItems(device),
            ApparatTyp.Schalldaempfer => GetSchalldaempferItems(),
            ApparatTyp.Tropfenabscheider => GetTropfenabscheiderItems(),
            ApparatTyp.Mischbox => GetRegelklappeItems(device),
            ApparatTyp.Geraet when IstWrg(device) => GetWrgItems(device),
            _ => GetGenericItems()
        };
    }

    private static IReadOnlyList<string> GetFilterItems(
        MaintenanceDeviceSelection d)
    {
        var items = new List<string>
        {
            "Sichtkontrolle auf Verschmutzung, Beschädigung und korrekte Einbaulage",
            "Filtereinsatz auf Zustand und Verformung prüfen",
            "Druckverlust über Filter messen und mit Grenzwert vergleichen",
            "Filterwechsel bei Überschreitung des maximalen Differenzdrucks durchführen",
            "Dichtheit des Filterrahmens und der Filteranlagedichtungen prüfen",
            "Filtergehäuse innen reinigen",
            "Neuen Filter gemäss Herstellerangaben einsetzen und einrasten",
            "Einbaurichtung (Strömungsrichtung) beachten",
        };
        if (!string.IsNullOrWhiteSpace(d.Filterklasse))
            items.Add($"Filterklasse {d.Filterklasse} einhalten");
        if (d.HygieneRelevant)
            items.Add("Hygienische Inspektion durchführen");
        return items.AsReadOnly();
    }

    private static IReadOnlyList<string> GetVentilatorItems(
        MaintenanceDeviceSelection d)
    {
        var items = new List<string>
        {
            "Laufrad auf Verschmutzung und Unwucht prüfen, ggf. reinigen",
            "Lagergeräusche kontrollieren (Lautstärke, ungewöhnliche Frequenzen)",
            "Befestigungen und Schraubenverbindungen auf festen Sitz prüfen",
            "Schwingungen und Vibrationen messen / kontrollieren",
            "Motor und Antrieb visuell prüfen (Temperatur, Geruch, Zustand)",
            "Riemenantrieb / Keilriemen auf Zustand, Spannung und Flucht prüfen (falls vorhanden)",
            "Frequenzumrichter auf Fehlermeldungen und Betriebsdaten kontrollieren",
            "Drehzahl und Volumenstrom messen und mit Soll vergleichen",
        };
        if (!string.IsNullOrWhiteSpace(d.VentilatorAntrieb))
            items.Add($"Antriebsart {d.VentilatorAntrieb} spezifisch kontrollieren");
        return items.AsReadOnly();
    }

    private static IReadOnlyList<string> GetLufterhitzerItems(
        MaintenanceDeviceSelection d)
    {
        var items = new List<string>
        {
            "Registerflächen auf Verschmutzung prüfen und ggf. reinigen",
            "Lamellenzustand auf Beschädigung und Verformung kontrollieren",
            "Dichtheit der Anschlüsse und Rohrleitungen prüfen",
            "Frostschutz- und Temperaturfühler auf Funktion prüfen",
            "Ventile und Regelorgane auf Funktion und Leckage kontrollieren",
            "Entwässerungsventile und Entlüftung prüfen",
            "Ausdehnungsgefäss und Druckhaltung kontrollieren (falls vorhanden)",
        };
        if (!string.IsNullOrWhiteSpace(d.HeizKuehlMedium))
            items.Add($"Medium {d.HeizKuehlMedium}: Qualität, Temperatur und Druck prüfen");
        return items.AsReadOnly();
    }

    private static IReadOnlyList<string> GetLuftkuehlerItems(
        MaintenanceDeviceSelection d)
    {
        var items = new List<string>
        {
            "Registerflächen reinigen (Hochdruckreiniger / Reinigungsmittel gemäss Hersteller)",
            "Lamellen auf Beschädigung und Verformung prüfen",
            "Kondensatwanne reinigen und auf Risse / Undichtheiten prüfen",
            "Kondensatablauf und Siphon auf Funktion und Verstopfung prüfen",
            "Dichtheit der Kältewasser- / Kältemittelanschlüsse prüfen",
            "Hygienischen Zustand der Kühlflächen und Wanne kontrollieren",
            "Kältekompressor und Kreislauf prüfen (falls DX-System)",
        };
        if (!string.IsNullOrWhiteSpace(d.HeizKuehlMedium))
            items.Add($"Kühlmedium {d.HeizKuehlMedium}: Qualität, Temperatur und Druck prüfen");
        if (d.HygieneRelevant)
            items.Add("Mikrobiologische Untersuchung der Kondensatwanne (bei Hygienebedarf)");
        return items.AsReadOnly();
    }

    private static IReadOnlyList<string> GetBefeuchterItems(
        MaintenanceDeviceSelection d)
    {
        var items = new List<string>
        {
            "Hygienische Prüfung",
            "Wasserqualität prüfen (Leitfähigkeit, pH-Wert, Keimzahl)",
            "Düsen / Sprühelemente auf Verstopfung und Zustand prüfen",
            "Tropfenabscheider kontrollieren und reinigen",
            "Verkalkungen, Biofilm und Ablagerungen prüfen und beseitigen",
            "Sicherheitseinrichtungen (Wasserstandssensor, Überlauf) prüfen",
            "Wasseraufbereitung und Enthärtungsanlage kontrollieren",
            "Auffangwanne und Ablauf reinigen",
        };
        if (!string.IsNullOrWhiteSpace(d.BefeuchterTyp))
            items.Add($"Befeuchtungsart {d.BefeuchterTyp}: Spezifische Wartungspunkte gemäss Herstellerangaben");
        return items.AsReadOnly();
    }

    private static IReadOnlyList<string> GetSchalldaempferItems()
    {
        return new List<string>
        {
            "Sichtprüfung auf Beschädigung der Dämpferkulissen und Abdeckungen",
            "Kulissen auf Verschmutzung und Faserflucht prüfen",
            "Dichtheit des Gehäuses und der Flanschverbindungen prüfen",
            "Druckverlust über Schalldämpfer messen und kontrollieren",
            "Strömungsgeräusche und ungewöhnliche Lärmquellen identifizieren",
        }.AsReadOnly();
    }

    private static IReadOnlyList<string> GetTropfenabscheiderItems()
    {
        return new List<string>
        {
            "Abscheidelamellen auf Zustand und Verstopfung prüfen",
            "Auffangwanne und Ablauf reinigen",
            "Dichtheit zum Gehäuse kontrollieren",
            "Abscheider reinigen und auf korrekte Einbaulage prüfen",
            "Hygienischen Zustand bewerten",
        }.AsReadOnly();
    }

    private static IReadOnlyList<string> GetRegelklappeItems(
        MaintenanceDeviceSelection d)
    {
        var items = new List<string>
        {
            "Freie Beweglichkeit der Klappenblätter prüfen",
            "Antrieb und Stellmotor auf Funktion und Betriebsstellung prüfen",
            "Rückmeldesignal mit tatsächlicher Klappenstellung vergleichen",
            "Gehäuse auf Verschmutzung und Korrosion prüfen",
            "Klappenblätter und Dichtungen auf Zustand prüfen",
            "Lagerung der Klappenblätter auf Leichtgängigkeit und Verschleiss prüfen",
        };
        if (d.BrandschutzRelevant)
        {
            items.Add("⚠ Brandschutzfunktion gemäss Prüfplan prüfen (Auslösung und Rückstellung)");
            items.Add("⚠ Keine Blockierung oder Verschmutzung im Klappenbereich");
            items.Add("⚠ Kennzeichnung und Zugänglichkeit sicherstellen");
            items.Add("⚠ Wartungsprotokoll gemäss Brandschutzvorschriften führen");
        }
        return items.AsReadOnly();
    }

    /// <summary>
    /// Ist mit der Art «Gerät» eine Wärmerückgewinnung gemeint? Von Hand angefügte Apparate haben
    /// dieselbe Art; als Wärmerückgewinnung gelten sie, sobald man eine Bauart einträgt.
    /// </summary>
    private static bool IstWrg(MaintenanceDeviceSelection d)
        => !string.IsNullOrWhiteSpace(d.WrgTypBezeichnung)
           || d.Name.Contains("Wärmerückgewinnung", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Wartungsarbeiten je Bauart: Nur der Plattenwärmetauscher hat eine Bypassklappe, nur der
    /// Rotationswärmetauscher Antrieb und Lager, nur das Kreislaufverbundsystem Pumpe und Wasser.
    /// </summary>
    private static IReadOnlyList<string> GetWrgItems(
        MaintenanceDeviceSelection d)
    {
        bool Bauart(params string[] woerter)
            => woerter.Any(w => d.WrgTypBezeichnung.Contains(w, StringComparison.OrdinalIgnoreCase));

        var items = new List<string>
        {
            "Tauscherflächen auf Verschmutzung prüfen und reinigen",
            "Wirkungsbeeinträchtigung durch Verschmutzung messen",
            "Kondensat und Entwässerung kontrollieren",
        };

        if (Bauart("Rotor", "Rotation"))
        {
            items.Add("Antrieb, Riemen und Drehzahlregelung kontrollieren");
            items.Add("Lager und bewegliche Teile prüfen und ggf. schmieren");
            items.Add("Dichtungen am Rotor und Dichtheit zwischen Zu- und Abluftseite kontrollieren");
        }
        else if (Bauart("Kreislauf", "KVS"))
        {
            items.Add("Umwälzpumpe und Regelventil auf Funktion prüfen");
            items.Add("Druck, Füllstand und Entlüftung des Kreislaufs kontrollieren");
            items.Add("Frostsicherheit der Kreislaufflüssigkeit messen");
            items.Add("Register und Leitungen auf Dichtheit prüfen");
        }
        else if (Bauart("Platte"))
        {
            items.Add("Bypassklappe: Beweglichkeit, Stellung und Antrieb prüfen");
            items.Add("Dichtheit zwischen Zu- und Abluftseite kontrollieren");
        }
        else
        {
            items.Add("Leistungsregelung (Bypassklappe, Drehzahl oder Pumpe) auf Funktion prüfen");
            items.Add("Dichtheit zwischen Zu- und Abluftseite kontrollieren");
        }

        if (!string.IsNullOrWhiteSpace(d.WrgTypBezeichnung))
            items.Add($"WRG-Typ {d.WrgTypBezeichnung}: Herstellerspezifische Wartungspunkte beachten");
        return items.AsReadOnly();
    }

    private static IReadOnlyList<string> GetGenericItems()
    {
        return new List<string>
        {
            "Sichtprüfung auf Verschmutzung, Korrosion und mechanische Schäden",
            "Befestigungen und Verbindungen prüfen",
            "Funktion gemäss Betriebsanleitung kontrollieren",
            "Gehäuse / Verkleidung auf Dichtheit und Zustand prüfen",
        }.AsReadOnly();
    }

    // ── Measurement / check points ────────────────────────────────────────

    internal static IReadOnlyList<string> GetMeasurePoints(
        MaintenanceDeviceSelection device)
    {
        return device.Typ switch
        {
            ApparatTyp.Filter =>
                new[] { "Differenzdruck [Pa]", "Zustand der Filterfläche (visuell)" },
            ApparatTyp.Ventilator =>
                new[] { "Volumenstrom [m³/h]", "Druckerhöhung [Pa]", "Motorstrom [A]", "Vibration / Schwingung" },
            ApparatTyp.Lufterhitzer =>
                new[] { "Zulufttemperatur nach Register [°C]", "Vorlauf- / Rücklauftemperatur [°C]" },
            ApparatTyp.Luftkuehler =>
                new[] { "Zulufttemperatur nach Register [°C]", "Kühlwassertemperatur [°C]", "Kondensatmenge [l/h]" },
            ApparatTyp.Befeuchter =>
                new[] { "Relative Feuchte nach Befeuchter [%]", "Wasserqualität (Leitfähigkeit, pH)", "Keimzahl" },
            ApparatTyp.Geraet when IstWrg(device) =>
                new[] { "WRG-Wirkungsgrad (Temperatur) [%]", "Druckverlust Zu-/Abluft [Pa]" },
            _ => Array.Empty<string>()
        };
    }

    // ── Safety notes ──────────────────────────────────────────────────────

    internal static IReadOnlyList<string> GetSafetyNotes(
        MaintenanceDeviceSelection device)
    {
        var notes = new List<string>();

        if (device.Typ == ApparatTyp.Befeuchter || device.HygieneRelevant)
        {
            notes.Add("Hygieneschutzausrüstung tragen (Atemschutzmaske, Handschuhe)");
            notes.Add("Befund der hygienischen Inspektion dokumentieren");
        }

        if (device.BrandschutzRelevant)
        {
            notes.Add("Brandschutzrelevante Funktionen nur durch autorisiertes Personal prüfen");
            notes.Add("Wartungsprotokoll gemäss Brandschutznachweis führen");
        }

        if (device.Typ == ApparatTyp.Ventilator)
        {
            notes.Add("Laufrad erst nach vollständigem Stillstand berühren");
            notes.Add("Frequenzumrichter vor Wartung spannungsfrei schalten");
        }

        if (device.Typ is ApparatTyp.Lufterhitzer
                       or ApparatTyp.Luftkuehler)
        {
            notes.Add("Hydrauliksystem auf Restdruck prüfen, bevor Verbindungen gelöst werden");
        }

        return notes.AsReadOnly();
    }

    // ── Recommended intervals ─────────────────────────────────────────────

    internal static string GetRecommendedInterval(ApparatTyp typ)
    {
        return typ switch
        {
            ApparatTyp.Filter          => "Monatlich (Sichtkontrolle) / Quartalsweise (Druckverlust) / Bei Bedarf (Wechsel)",
            ApparatTyp.Ventilator       => "Halbjährlich / Jährlich (vollständige Inspektion)",
            ApparatTyp.Lufterhitzer     => "Jährlich / Vor Heizsaison",
            ApparatTyp.Luftkuehler      => "Jährlich / Vor Kühlsaison",
            ApparatTyp.Befeuchter       => "Monatlich (Hygiene) / Quartalsweise (vollständig)",
            ApparatTyp.Schalldaempfer   => "Jährlich",
            ApparatTyp.Regenhut         => "Jährlich",
            ApparatTyp.Tropfenabscheider => "Monatlich / Bei Bedarf",
            ApparatTyp.Mischbox         => "Halbjährlich",
            ApparatTyp.Geraet           => "Halbjährlich / Jährlich",
            _                            => "Gemäss Herstellerangaben"
        };
    }

    // ── Type-specific additional info ─────────────────────────────────────

    private static void AddTypeSpecificInfo(
        List<string> items,
        MaintenanceDeviceSelection device)
    {
        if (!string.IsNullOrWhiteSpace(device.Zugaenglichkeit))
        {
            items.Add(string.Empty);
            items.Add($"Zugänglichkeit / Revisionsöffnung: {device.Zugaenglichkeit}");
        }
    }

    // ── Text formatting helpers ───────────────────────────────────────────

    private static void AppendSection(
        StringBuilder sb,
        MaintenanceDocumentSection section)
    {
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
        sb.AppendLine(section.Title);
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
        sb.AppendLine();

        foreach (var item in section.Items)
            sb.AppendLine(item);

        sb.AppendLine();
    }
}
