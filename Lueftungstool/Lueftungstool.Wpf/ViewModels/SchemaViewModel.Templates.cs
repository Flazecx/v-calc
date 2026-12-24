using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Persistence;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>Ein Vorlagen-Chip in der Schema-Toolbar.</summary>
public sealed partial class SchemaTemplateVm : ObservableObject
{
    public SchemaTemplateDto Dto { get; }
    public string Name => Dto.Name;
    public bool IsBuiltIn => Dto.IsBuiltIn;

    [ObservableProperty] private bool isActive;

    public SchemaTemplateVm(SchemaTemplateDto dto) => Dto = dto;
}

public partial class SchemaViewModel
{
    // ── Schema-Vorlagen: „Basic" (Hersteller) + eigene, app-weit gespeichert ──

    public ObservableCollection<SchemaTemplateVm> SchemaTemplates { get; } = new();

    /// <summary>
    /// Wird während des Vorlagen-Batches gesetzt: die View öffnet dann NICHT den
    /// „Apparat bearbeiten"-Dialog beim Hinzufügen jedes Geräts (dieser ist nur für
    /// den manuellen Einzel-Add gedacht). Ohne das poppte pro Vorlagen-Gerät ein
    /// Dialog auf und die Parameter-Übernahme brach ab, weil die View LastAddedDevice
    /// zwischenzeitlich zurücksetzte.
    /// </summary>
    public bool SuppressNewDeviceAutoEdit { get; private set; }

    /// <summary>Zuletzt angewendete Vorlage (markiert den aktiven Chip).</summary>
    [ObservableProperty] private string? activeTemplateId;

    partial void OnActiveTemplateIdChanged(string? value)
    {
        foreach (var t in SchemaTemplates)
            t.IsActive = t.Dto.Id == value;
    }

    /// <summary>
    /// Lädt „Basic" + gespeicherte Vorlagen. Wird von der View beim Laden aufgerufen,
    /// damit der Konstruktor (und damit Tests) ohne Datei-IO bleibt.
    /// </summary>
    public void LoadSchemaTemplates()
    {
        SchemaTemplates.Clear();
        foreach (var dto in SchemaTemplateStore.LoadAllWithBasic())
            SchemaTemplates.Add(new SchemaTemplateVm(dto) { IsActive = dto.Id == ActiveTemplateId });
    }

    /// <summary>„+"-Button: speichert die aktuelle Kette als neue benannte Vorlage.</summary>
    public SchemaTemplateDto SaveCurrentAsTemplate(string name)
    {
        var dto = CaptureTemplate(name);
        var user = SchemaTemplateStore.LoadAll();
        user.Add(dto);
        SchemaTemplateStore.SaveAll(user);
        LoadSchemaTemplates();
        ActiveTemplateId = dto.Id;
        return dto;
    }

    /// <summary>
    /// Snapshot des aktuellen Schemas als Vorlage — bewusst ohne projektspezifische
    /// Teile (Positionen, Ids, IoPoints, RoomLinks): Beim Anwenden entstehen
    /// Position und Nummerierung neu über den normalen Add-Pfad.
    /// <para>
    /// Die Apparate stehen je Luftart in der gezeichneten Reihenfolge von links nach rechts –
    /// in dieser Reihenfolge vergibt das Anwenden die Plätze, die Reihenfolge entlang der Luft
    /// bleibt also auch nach dem Verschieben von Apparaten erhalten. Ein Umluft-Paar behält
    /// seine Verbindung; beim Anwenden erhält es eine neue Kennung.
    /// </para>
    /// </summary>
    public SchemaTemplateDto CaptureTemplate(string name) => new()
    {
        Name = name,
        AnlagenArt = AnlagenArt,
        WrgEnabled = WrgEnabled,
        SelectedWrgTyp = SelectedWrgTyp,
        WrgEpsT_text = WrgEpsT_text,
        WrgEpsX_text = WrgEpsX_text,
        FrostschutzEnabled = FrostschutzEnabled,
        FrostLimit_C_text = FrostLimit_C_text,
        Devices = DevicesInDrawnOrder().Select(d => new DeviceDto
        {
            Medium = d.Medium,
            Typ = d.Typ,
            Name = d.Name ?? "",
            Params = new Dictionary<string, string>(d.Params),
            ParamsSummer = d.ParamsSummer.Count == 0 ? null : new Dictionary<string, string>(d.ParamsSummer),
            ParamsWinter = d.ParamsWinter.Count == 0 ? null : new Dictionary<string, string>(d.ParamsWinter),
            ActiveSummer = d.ActiveSummer,
            ActiveWinter = d.ActiveWinter,
            IncludePressure = d.IncludePressure,
            IncludeSound = d.IncludeSound,
            SoundIsSource = d.SoundIsSource,
            SoundIsDamper = d.SoundIsDamper,
            SoundCount = d.SoundCount,
            SoundMode = d.SoundMode,
            RegelTyp = string.IsNullOrEmpty(d.RegelTyp) ? null : d.RegelTyp,
            CustomSymbolId = d.CustomSymbolId,
            LinkId = IsLinkedUmluft(d) ? d.LinkId : null,
        }).ToList(),
    };

    /// <summary>Verbundener Teil eines Umluft-Paars (Umluftklappe oder Umluft-Abgriff).</summary>
    private static bool IsLinkedUmluft(DeviceViewModel d)
        => d.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff
           && !string.IsNullOrWhiteSpace(d.LinkId);

    /// <summary>
    /// Apparate je Luftart in der gezeichneten Reihenfolge (von links nach rechts); die Luftarten
    /// bleiben in der Folge, in der sie in der Apparateliste zuerst vorkommen.
    /// </summary>
    private List<DeviceViewModel> DevicesInDrawnOrder()
    {
        var rang = new Dictionary<Medium, int>();
        foreach (var d in Devices)
            rang.TryAdd(d.Medium, rang.Count);

        return Devices
            .Select((d, index) => (d, index))
            .OrderBy(t => rang[t.d.Medium])
            .ThenBy(t => t.d.X)
            .ThenBy(t => t.index)
            .Select(t => t.d)
            .ToList();
    }

    /// <summary>
    /// Text der Rückfrage, bevor eine Vorlage die Apparate des Schemas ersetzt;
    /// <c>null</c>, solange das Schema leer ist und nichts verloren geht.
    /// </summary>
    public string? RueckfrageVorVorlage(string? vorlage) => Devices.Count == 0
        ? null
        : $"Vorlage «{vorlage}» anwenden? {(Devices.Count == 1 ? "1 Apparat wird" : $"{Devices.Count} Apparate werden")} "
          + "dabei ersetzt, samt Werten und IO-Punkten. Das lässt sich nicht rückgängig machen.";

    /// <summary>
    /// Wendet eine Vorlage an (Muster <see cref="ApplyAnlageTemplate"/>): Batch mit
    /// unterdrücktem Recalc; Geräte laufen über den normalen Add-Pfad (Position,
    /// Nummerierung, Parameter-Defaults) und erhalten danach die Vorlagen-Werte.
    /// </summary>
    public void ApplySchemaTemplate(SchemaTemplateDto dto, bool replaceExisting)
    {
        _suppressRecalc = true;
        SuppressNewDeviceAutoEdit = true;
        try
        {
            if (replaceExisting)
            {
                Devices.Clear();
                SelectedDevice = null;
                _nextId = 1;
                _regelkreisOffsets.Clear(); // galten der alten Kette
            }

            AnlagenArt = dto.AnlagenArt;
            WrgEnabled = dto.WrgEnabled;
            if (dto.WrgEnabled)
                SelectedWrgTyp = dto.SelectedWrgTyp;
            WrgEpsT_text = dto.WrgEpsT_text;
            WrgEpsX_text = dto.WrgEpsX_text;
            FrostschutzEnabled = dto.FrostschutzEnabled;
            FrostLimit_C_text = dto.FrostLimit_C_text;

            // Umluft-Paare der Vorlage: je Verbindung eine neue, im Schema freie Kennung.
            var umluftKennungen = new Dictionary<string, string>();

            foreach (var dd in dto.Devices)
            {
                AddDeviceInternal(dd.Medium, dd.Typ, dd.RegelTyp);
                var dev = LastAddedDevice;
                if (dev is null) continue;

                if (!string.IsNullOrWhiteSpace(dd.LinkId)
                    && dev.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff)
                {
                    if (!umluftKennungen.TryGetValue(dd.LinkId, out var kennung))
                        umluftKennungen[dd.LinkId] = kennung = $"UML{NextUmlIndex()}";
                    dev.LinkId = kennung;
                }

                if (dd.Params is { Count: > 0 })
                    foreach (var kv in dd.Params)
                        dev.Params[kv.Key] = kv.Value ?? "";
                if (dd.ParamsSummer is { Count: > 0 })
                    foreach (var kv in dd.ParamsSummer)
                        dev.ParamsSummer[kv.Key] = kv.Value ?? "";
                if (dd.ParamsWinter is { Count: > 0 })
                    foreach (var kv in dd.ParamsWinter)
                        dev.ParamsWinter[kv.Key] = kv.Value ?? "";

                // Vorlagen älterer Stände: überholte Standardwerte ersetzen
                Utilities.ApparatUtilities.MigrateLegacyParams(dev.Typ, dev.Params);
                Utilities.ApparatUtilities.MigrateLegacyParams(dev.Typ, dev.ParamsSummer);
                Utilities.ApparatUtilities.MigrateLegacyParams(dev.Typ, dev.ParamsWinter);

                dev.ActiveSummer = dd.ActiveSummer;
                dev.ActiveWinter = dd.ActiveWinter;
                dev.IncludePressure = dd.IncludePressure;
                dev.IncludeSound = dd.IncludeSound;
                dev.SoundIsSource = dd.SoundIsSource;
                dev.SoundIsDamper = dd.SoundIsDamper;
                dev.SoundCount = dd.SoundCount <= 0 ? 1 : dd.SoundCount;
                dev.SoundMode = dd.SoundMode;
                dev.CustomSymbolId = dd.CustomSymbolId;
                dev.NotifyParamsChanged();
            }

            // Verbundene Paare ausrichten (Abgriff folgt der Umluftklappe); Vorlagen älterer
            // Stände kennen die Verbindung nicht – dort die Paare in der Reihenfolge bilden.
            foreach (var klappe in Devices.Where(d => d.Typ == ApparatTyp.Mischbox).ToList())
                SyncUmluftFromMischbox(klappe);
            PairUnlinkedUmluft();
        }
        finally
        {
            _suppressRecalc = false;
            SuppressNewDeviceAutoEdit = false;
            // Kein Auto-Edit-Dialog für das zuletzt per Vorlage hinzugefügte Gerät.
            LastAddedDevice = null;
        }

        RequestSnap();
        if (replaceExisting)
            InitGeraetRahmenDefault(force: true); // neue Kette, neuer Rahmen
        RequestRecalc();
        RebuildDerivedControlConcept();
        DevicesView?.Refresh();
        DevicesCanvasView?.Refresh();
        RebuildUmluftLinks();

        ActiveTemplateId = dto.Id;
    }

    /// <summary>Löscht eine gespeicherte Vorlage („Basic" ist nicht löschbar).</summary>
    public void DeleteSchemaTemplate(string id)
    {
        var user = SchemaTemplateStore.LoadAll();
        user.RemoveAll(t => t.Id == id);
        SchemaTemplateStore.SaveAll(user);
        if (ActiveTemplateId == id)
            ActiveTemplateId = null;
        LoadSchemaTemplates();
    }

    /// <summary>Übernimmt eine im Popup bearbeitete Vorlage in den Speicher (nicht für „Basic").</summary>
    public void UpdateSchemaTemplate(SchemaTemplateDto dto)
    {
        if (dto.IsBuiltIn) return;

        var user = SchemaTemplateStore.LoadAll();
        var idx = user.FindIndex(t => t.Id == dto.Id);
        if (idx >= 0) user[idx] = dto;
        else user.Add(dto);
        SchemaTemplateStore.SaveAll(user);
        LoadSchemaTemplates();
    }
}
