using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Acoustics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    /// <summary>
    /// Umrechnung der zuletzt geladenen Lagen aus dem früheren, schmaleren Schema;
    /// <c>null</c>, wenn sie zum heutigen Schema passen.
    /// </summary>
    private Func<double, double>? _umrechnungAlterLagen;

    /// <summary>
    /// Serialises only the schema-specific fields into a <see cref="SchemaDto"/>
    /// suitable for per-anlage persistence.
    /// </summary>
    public SchemaDto ToSchemaDto()
    {
        var p = ToProjectDto();
        return new SchemaDto
        {
            WrgEnabled = p.WrgEnabled,
            SelectedWrgTyp = p.SelectedWrgTyp,
            WrgEpsT_text = p.WrgEpsT_text,
            WrgEpsX_text = p.WrgEpsX_text,
            UseWinter = p.UseWinter,
            FrostschutzEnabled = p.FrostschutzEnabled,
            FrostLimit_C_text = p.FrostLimit_C_text,
            ShowDeviceTextOnBlocks = p.ShowDeviceTextOnBlocks,
            AnlagenArt = AnlagenArt,
            HxShowOccupantLoad = HxShowOccupantLoad,
            GeraetRahmenVisible = GeraetRahmenVisible,
            GeraetX = GeraetX,
            GeraetY = GeraetY,
            GeraetWidth = GeraetWidth,
            GeraetHeight = GeraetHeight,
            FloorPlanDxfPath = FloorPlanFilePath,
            FloorPlanScale = FloorPlanScalePixelsPerMm,
            FloorPlanOffsetX = FloorPlanOffsetX,
            FloorPlanOffsetY = FloorPlanOffsetY,
            FloorPlanOpacity = FloorPlanOpacity,
            FloorPlanVisible = FloorPlanVisible,
            Devices = p.Devices,
            GlobalSoundDevices = p.GlobalSoundDevices,
            ManualSoundDevices = p.ManualSoundDevices,
            SoundGrenzwert = p.SoundGrenzwert,
            SoundRoom = p.SoundRoom,
            SoundOrder = p.SoundOrder,
            DuctLoss = p.DuctLoss,
            EnergyOperatingHoursPerA = EnergyReport.OperatingHoursPerA,
            EnergyHdd_KdPerA = EnergyReport.Heizgradtage,
            EnergyEtaJeVentilator = true,
            EnergyOwnVdotSupply_m3h = EnergyReport.VdotZuluft.EigenerWert,
            EnergyOwnVdotExhaust_m3h = EnergyReport.VdotAbluft.EigenerWert,
            EnergyOwnDpSupply_Pa = EnergyReport.DruckZuluft.EigenerWert,
            EnergyOwnDpExhaust_Pa = EnergyReport.DruckAbluft.EigenerWert,
            EnergyOwnWrgEpsT_Percent = EnergyReport.Rueckwaermzahl.EigenerWert,
            EnergyOwnEtaSupply_Percent = EnergyReport.EtaZuluft.EigenerWert,
            EnergyOwnEtaExhaust_Percent = EnergyReport.EtaAbluft.EigenerWert,
            ReglNachtAuskuehlung = p.ReglNachtAuskuehlung,
            ReglCo2Steuerung = p.ReglCo2Steuerung,
            ReglVav = p.ReglVav,
            ReglKvr = p.ReglKvr,
            ReglWrgSteuerung = p.ReglWrgSteuerung,
            ReglFrostschutzSteuerung = p.ReglFrostschutzSteuerung,
            ReglBedarfsgefuehrt = p.ReglBedarfsgefuehrt,
            ReglAnwesenheit = p.ReglAnwesenheit,
            ReglBetriebsart = p.ReglBetriebsart,
            ReglBrandfall = p.ReglBrandfall,
            ReglFreigabeNachlauf = p.ReglFreigabeNachlauf,
            RoomLinks = RoomLinksToDto(),
            IoPoints = IoPointsToDto(),
            RegelkreisOffsets = RegelkreisOffsetsToDto(),
            DeactivatedIoEntryTags = _deactivatedIoEntryTags.ToList(),
            IoPointOverrides = _ioPointOverrides.Values.Select(o => new IoPointOverrideDto
            {
                SourceId    = o.SourceId,
                Tag         = o.Tag,
                Bezeichnung = o.Bezeichnung,
                Einheit     = o.Einheit,
                Bemerkung   = o.Bemerkung,
                SignalType  = o.SignalType,
                IsDeactivated = o.IsDeactivated,
            }).ToList(),
            ManualIoEntries = _manualIoEntries.Select(e => new ManualIoEntryDto
            {
                Id          = e.Id,
                Tag         = e.Tag,
                Bezeichnung = e.Bezeichnung,
                IoTyp       = e.IoTyp,
                Kategorie   = e.Kategorie.ToString(),
                Apparat     = e.Apparat,
                Einheit     = e.Einheit,
                Bemerkung   = e.Bemerkung,
            }).ToList(),
            TextBlockOverrides = _textBlockOverrides.Select(o => new TextBlockOverrideDto
            {
                SectionKey               = o.SectionKey,
                Heading                  = o.Heading,
                Content                  = o.Content,
                IsDeactivated            = o.IsDeactivated,
                GeneratedContentBaseline = o.GeneratedContentBaseline,
                GeneratedHeadingBaseline = o.GeneratedHeadingBaseline,
            }).ToList(),
            ManualTextBlocks = _manualTextBlocks.Select(b => new ManualTextBlockDto
            {
                SectionKey = b.SectionKey,
                Heading    = b.Heading,
                Content    = b.Content,
                SortOrder  = b.SortOrder,
            }).ToList(),
            ControlConcept = DerivedControlConcept,
        };
    }

    /// <summary>
    /// Stellt den Wirkungsgrad der Ventilatoren in der Energiebewertung wieder her.
    /// <para>
    /// Ältere Projekte kannten einen Ventilator- und einen Motorwirkungsgrad für beide
    /// Ventilatoren. Ihr Produkt bleibt als eigener Wert erhalten, wo es vom Wert am Ventilator
    /// im Schema abweicht – so ändert sich beim Öffnen kein Ergebnis still. Der Anwender
    /// schaltet mit «übernehmen» auf den Wert des Ventilators um.
    /// </para>
    /// </summary>
    private void RestoreFanEfficiency(SchemaDto dto)
    {
        if (dto.EnergyEtaJeVentilator)
        {
            EnergyReport.EtaZuluft.SetzeEigenenWert(dto.EnergyOwnEtaSupply_Percent);
            EnergyReport.EtaAbluft.SetzeEigenenWert(dto.EnergyOwnEtaExhaust_Percent);
            return;
        }

        var bisher = Lueftungstool.Core.Energy.EnergyCalc.TotalEfficiency_Percent(
            dto.EnergyEtaFanPercent, dto.EnergyEtaMotorPercent);

        EnergyReport.EtaZuluft.SetzeEigenenWert(EigenerWertWennAbweichend(bisher, supplySide: true));
        EnergyReport.EtaAbluft.SetzeEigenenWert(EigenerWertWennAbweichend(bisher, supplySide: false));
    }

    /// <summary>null (= übernehmen), wenn der bisherige Wert dem Ventilator im Schema entspricht.</summary>
    private double? EigenerWertWennAbweichend(double bisher, bool supplySide)
    {
        if (!(bisher > 0)) return null;

        var schema = FanEfficiencyOfSide(supplySide).EtaPercent;
        return Math.Abs(bisher - schema) <= 0.05 ? null : bisher;
    }

    /// <summary>
    /// Restores schema-specific state from a <see cref="SchemaDto"/>.
    /// </summary>
    public void ApplySchemaDto(SchemaDto dto, bool recalc = false)
    {
        // Anlagenart früh setzen, damit GetLimit beim Geräte-Snap (in ApplyProjectDto) und beim
        // anschliessenden Positionieren bereits die richtige (ggf. unidirektionale) Geometrie liefert.
        AnlagenArt = dto.AnlagenArt;

        ApplyProjectDto(new ProjectDto
        {
            WrgEnabled = dto.WrgEnabled,
            SelectedWrgTyp = dto.SelectedWrgTyp,
            WrgEpsT_text = dto.WrgEpsT_text,
            WrgEpsX_text = dto.WrgEpsX_text,
            UseWinter = dto.UseWinter,
            FrostschutzEnabled = dto.FrostschutzEnabled,
            FrostLimit_C_text = dto.FrostLimit_C_text,
            ShowDeviceTextOnBlocks = dto.ShowDeviceTextOnBlocks,
            Devices = dto.Devices ?? new(),
            GlobalSoundDevices = dto.GlobalSoundDevices ?? new(),
            ManualSoundDevices = dto.ManualSoundDevices ?? new(),
            SoundGrenzwert = dto.SoundGrenzwert,
            SoundRoom = dto.SoundRoom,
            SoundOrder = dto.SoundOrder,
            DuctLoss = dto.DuctLoss,
            RoomLinks = dto.RoomLinks ?? new(),
            ReglNachtAuskuehlung = dto.ReglNachtAuskuehlung,
            ReglCo2Steuerung = dto.ReglCo2Steuerung,
            ReglVav = dto.ReglVav,
            ReglKvr = dto.ReglKvr,
            ReglWrgSteuerung = dto.ReglWrgSteuerung,
            ReglFrostschutzSteuerung = dto.ReglFrostschutzSteuerung,
            ReglBedarfsgefuehrt = dto.ReglBedarfsgefuehrt,
            ReglAnwesenheit = dto.ReglAnwesenheit,
            ReglBetriebsart = dto.ReglBetriebsart,
            ReglBrandfall = dto.ReglBrandfall,
            ReglFreigabeNachlauf = dto.ReglFreigabeNachlauf,
        }, recalc: recalc);

        // Eingaben der energetischen Bewertung (ältere Projekte ohne Heizgradtage: Startwert)
        EnergyReport.OperatingHoursPerA = dto.EnergyOperatingHoursPerA;
        EnergyReport.Heizgradtage = dto.EnergyHdd_KdPerA ?? EnergyReportViewModel.DefaultHeizgradtage;
        // Eigene Werte anstelle der übernommenen (ältere Projekte: alles wird übernommen)
        EnergyReport.VdotZuluft.SetzeEigenenWert(dto.EnergyOwnVdotSupply_m3h);
        EnergyReport.VdotAbluft.SetzeEigenenWert(dto.EnergyOwnVdotExhaust_m3h);
        EnergyReport.DruckZuluft.SetzeEigenenWert(dto.EnergyOwnDpSupply_Pa);
        EnergyReport.DruckAbluft.SetzeEigenenWert(dto.EnergyOwnDpExhaust_Pa);
        EnergyReport.Rueckwaermzahl.SetzeEigenenWert(dto.EnergyOwnWrgEpsT_Percent);
        RestoreFanEfficiency(dto);
        EnergyReport.Recalc();

        // Restore HxShowOccupantLoad
        HxShowOccupantLoad = dto.HxShowOccupantLoad;

        // Restore Gehäuse-Rechteck (Luftaufbereitungsgerät). ApplyProjectDto hat oben bereits
        // RequestSnap → InitGeraetRahmenDefault aufgerufen; ein gespeicherter Rahmen (Width>0)
        // überschreibt das Default, ältere Projekte (Width==0) behalten den Auto-Fit. Wurden alte
        // Lagen umgerechnet, passt auch ein gespeicherter Rahmen nicht mehr.
        if (dto.GeraetWidth > 0 && _umrechnungAlterLagen is null)
        {
            GeraetRahmenVisible = dto.GeraetRahmenVisible;
            GeraetX = dto.GeraetX;
            GeraetY = dto.GeraetY;
            GeraetWidth = dto.GeraetWidth;
            GeraetHeight = dto.GeraetHeight;
        }
        else
        {
            InitGeraetRahmenDefault(force: true);
        }

        // Grundriss-Hinterlegung wiederherstellen (Pfad + Darstellung; Geometrie-Re-Import).
        RestoreFloorPlan(
            dto.FloorPlanDxfPath, dto.FloorPlanScale,
            dto.FloorPlanOffsetX, dto.FloorPlanOffsetY,
            dto.FloorPlanOpacity, dto.FloorPlanVisible);

        // Restore deactivated-tag set before IoPoints are applied (and before any re-sync).
        _deactivatedIoEntryTags.Clear();
        foreach (var tag in dto.DeactivatedIoEntryTags ?? Enumerable.Empty<string>())
            _deactivatedIoEntryTags.Add(tag);

        // Restore IoPoint overrides.
        _ioPointOverrides.Clear();
        foreach (var d in dto.IoPointOverrides ?? Enumerable.Empty<IoPointOverrideDto>())
        {
            _ioPointOverrides[d.SourceId] = new IoPointOverride
            {
                SourceId      = d.SourceId,
                Tag           = d.Tag,
                Bezeichnung   = d.Bezeichnung,
                Einheit       = d.Einheit,
                Bemerkung     = d.Bemerkung,
                SignalType    = d.SignalType,
                IsDeactivated = d.IsDeactivated,
            };
        }

        // Restore TextBlock overrides.
        _textBlockOverrides.Clear();
        foreach (var d in dto.TextBlockOverrides ?? Enumerable.Empty<TextBlockOverrideDto>())
        {
            _textBlockOverrides.Add(new TextBlockOverride
            {
                SectionKey               = d.SectionKey,
                Heading                  = d.Heading,
                Content                  = d.Content,
                IsDeactivated            = d.IsDeactivated,
                GeneratedContentBaseline = d.GeneratedContentBaseline,
                GeneratedHeadingBaseline = d.GeneratedHeadingBaseline,
            });
        }

        // Restore manually added Funktionsbeschrieb chapters.
        _manualTextBlocks.Clear();
        foreach (var d in dto.ManualTextBlocks ?? Enumerable.Empty<ManualTextBlockDto>())
        {
            _manualTextBlocks.Add(new FunctionTextBlock
            {
                SectionKey = d.SectionKey,
                Heading    = d.Heading,
                Content    = d.Content,
                SortOrder  = d.SortOrder,
                SourceKey  = "Manual",
                Origin     = FunctionTextBlockOrigin.ManuallyAdded,
            });
        }

        // Restore manually added IO entries.
        _manualIoEntries.Clear();
        foreach (var d in dto.ManualIoEntries ?? Enumerable.Empty<ManualIoEntryDto>())
        {
            var richtung = d.IoTyp is "AO" or "DO" ? IoRichtung.Ausgang : IoRichtung.Eingang;
            var signal = d.IoTyp is "AI" or "AO" ? IoSignalTyp.Analog : IoSignalTyp.Digital;
            Enum.TryParse<IoKategorie>(d.Kategorie, out var kategorie);
            _manualIoEntries.Add(new IoEntry
            {
                Id          = d.Id,
                Tag         = d.Tag,
                Bezeichnung = d.Bezeichnung,
                Richtung    = richtung,
                Signal      = signal,
                Kategorie   = kategorie,
                Apparat     = d.Apparat,
                Einheit     = d.Einheit,
                Bemerkung   = d.Bemerkung,
                Origin      = IoEntryOrigin.ManuallyAdded,
                SourceDescription = "Manuell hinzugefügt",
            });
        }

        ApplyRoomLinksFromDto(dto.RoomLinks);
        ApplyIoPointsFromDto(dto.IoPoints);
        ApplyRegelkreisOffsetsFromDto(dto.RegelkreisOffsets);

        // Restore persisted control-concept user values (setpoints, startup logic, etc.).
        // Must run after ApplyProjectDto so the derived concept has already been rebuilt
        // from the schema state; RestoreControlConceptUserValues then merges the
        // user-editable fields on top.
        // For old project files (dto.ControlConcept == null) this clears any stale
        // overrides so the schema-derived defaults are used.
        RestoreControlConceptUserValues(dto.ControlConcept);
    }

    /// <summary>
    /// Überträgt die gespeicherten Zeilennummern eines Strangs auf die geladenen Zeilen. Beim
    /// Speichern zählten die Apparate aus dem Schema in der Nummerierung mit; nach dem Laden
    /// stehen die Zeilen an anderer Stelle. Ohne verwertbare gespeicherte Nummern bleibt der
    /// Text, wie er ist.
    /// </summary>
    private static string StrangNrsNachLaden(
        string? text, IReadOnlyList<(int nr, DuctSegmentViewModel zeile)> gespeichert)
    {
        if (string.IsNullOrWhiteSpace(text)) return text ?? "";
        if (gespeichert.Count == 0 || gespeichert.Any(g => g.nr <= 0)
            || gespeichert.Select(g => g.nr).Distinct().Count() != gespeichert.Count)
            return text;

        return HydraulicBalancingViewModel.UebertrageNrs(
            text, gespeichert.ToDictionary(g => g.nr, g => g.zeile.Nr));
    }

    public ProjectDto ToProjectDto()
    {
        var supplyDtos = DuctLoss.SupplySegments
        .Where(r => !r.IsAutoFromSchema)
        .Select(r => new DuctSegmentDto(
        r.Nr, r.VdotM3h, r.ItemType, r.WidthM, r.HeightM, r.DiameterM,
        r.Material, r.RoughnessMm, r.LengthM, r.ZetaSum, r.DeviceDpPa,
        r.Label, r.IsFromLeitungsnetz, r.AutoVdot
        ))
        .ToList();

        var exhaustDtos = DuctLoss.ExhaustSegments
        .Where(r => !r.IsAutoFromSchema)
        .Select(r => new DuctSegmentDto(
        r.Nr, r.VdotM3h, r.ItemType, r.WidthM, r.HeightM, r.DiameterM,
        r.Material, r.RoughnessMm, r.LengthM, r.ZetaSum, r.DeviceDpPa,
        r.Label, r.IsFromLeitungsnetz, r.AutoVdot
        ))
        .ToList();

        var dto = new ProjectDto
        {
            WrgEnabled = WrgEnabled,
            SelectedWrgTyp = SelectedWrgTyp,
            WrgEpsT_text = WrgEpsT_text,
            WrgEpsX_text = WrgEpsX_text,
            UseWinter = UseWinter,
            FrostLimit_C_text = FrostLimit_C_text,
            FrostschutzEnabled = FrostschutzEnabled,
            ShowDeviceTextOnBlocks = ShowDeviceLabelsOnBlocks,
            DuctLoss = new DuctLossDto(
            DuctLoss.AirTempC,
            DuctLoss.KinematicViscosityMm2s,
            DuctLoss.FullLoadHoursHPerA,
            supplyDtos,
            exhaustDtos)
            {
                WrgDpPa = DuctLoss.WrgDpPa,
                IncludeApparate = DuctLoss.IncludeApparate,
                AutoViscosity = DuctLoss.AutoViscosity,
                HydraulicSupply = DuctLoss.HydraulicBalancing.SupplyStraenge
                    .Select(s => new HydraulicStrangDto(s.Name, s.SegmentNrsText))
                    .ToList(),
                HydraulicExhaust = DuctLoss.HydraulicBalancing.ExhaustStraenge
                    .Select(s => new HydraulicStrangDto(s.Name, s.SegmentNrsText))
                    .ToList(),
            },
        };

        foreach (var d in Devices)
        {
            dto.Devices.Add(new DeviceDto
            {
                Id = d.Id,
                Medium = d.Medium,
                Typ = d.Typ,
                Name = d.Name ?? "",
                X = d.X,
                Y = d.Y,
                Width = d.Width,
                Height = d.Height,
                Params = new Dictionary<string, string>(d.Params),
                ParamsSummer = d.ParamsSummer.Count == 0 ? null : new Dictionary<string, string>(d.ParamsSummer),
                ParamsWinter = d.ParamsWinter.Count == 0 ? null : new Dictionary<string, string>(d.ParamsWinter),

                LinkId = d.LinkId,
                CustomSymbolId = d.CustomSymbolId,

                ActiveSummer = d.ActiveSummer,
                ActiveWinter = d.ActiveWinter,
                IncludePressure = d.IncludePressure,
                IncludeSound = d.IncludeSound,
                SoundIsSource = d.SoundIsSource,
                SoundIsDamper = d.SoundIsDamper,
                SoundCount = d.SoundCount,
                SoundMode = d.SoundMode,
                RegelTyp = string.IsNullOrEmpty(d.RegelTyp) ? null : d.RegelTyp,


            });
        }


        EnsureGlobalSoundDevices();

        // direkt über DeviceDto persistieren (kein SoundDeviceDto mehr)
        dto.GlobalSoundDevices = GlobalSoundDevices.Select(ToSoundDeviceDto).ToList();
        dto.ManualSoundDevices = ManualSoundDevices.Select(ToSoundDeviceDto).ToList();
        dto.SoundGrenzwert = SoundGrenzwert;
        dto.SoundRoom = BuildSoundRoomDto();
        dto.SoundOrder = BuildSoundOrderDto();

        // Regeltechnik – allgemeine Funktionen
        dto.ReglNachtAuskuehlung = ReglNachtAuskuehlung;
        dto.ReglCo2Steuerung = ReglCo2Steuerung;
        dto.ReglVav = ReglVav;
        dto.ReglKvr = ReglKvr;
        dto.ReglWrgSteuerung = ReglWrgSteuerung;
        dto.ReglFrostschutzSteuerung = ReglFrostschutzSteuerung;
        dto.ReglBedarfsgefuehrt = ReglBedarfsgefuehrt;
        dto.ReglAnwesenheit = ReglAnwesenheit;
        dto.ReglBetriebsart = string.IsNullOrEmpty(ReglBetriebsart) ? null : ReglBetriebsart;
        dto.ReglBrandfall = ReglBrandfall;
        dto.ReglFreigabeNachlauf = ReglFreigabeNachlauf;

        SaveRoomLinksToDto(dto);

        return dto;

    }
    private static DeviceDto ToSoundDeviceDto(DeviceViewModel d) => new()
    {
        Id = d.Id,
        Medium = d.Medium,
        Typ = d.Typ,
        Name = d.Name ?? "",

        X = d.X,
        Y = d.Y,
        Width = d.Width,
        Height = d.Height,

        LinkId = d.LinkId,

        ActiveSummer = d.ActiveSummer,
        ActiveWinter = d.ActiveWinter,

        IncludePressure = d.IncludePressure,

        IncludeSound = d.IncludeSound,
        SoundIsSource = d.SoundIsSource,
        SoundIsDamper = d.SoundIsDamper,
        SoundCount = d.SoundCount,
        SoundMode = d.SoundMode,

        Params = new Dictionary<string, string>(d.Params),
        ParamsSummer = d.ParamsSummer.Count == 0 ? null : new Dictionary<string, string>(d.ParamsSummer),
        ParamsWinter = d.ParamsWinter.Count == 0 ? null : new Dictionary<string, string>(d.ParamsWinter),
    };
    private DeviceViewModel CreateSoundDeviceVm(DeviceDto sd)
    {
        var name = string.IsNullOrWhiteSpace(sd.Name) ? "Schall" : sd.Name.Trim();

        // X/Y sind für Schall-Zeilen aktuell nicht relevant, wir übernehmen sie trotzdem aus dem DTO
        // (falls du später z.B. eine Visualisierung/Positionierung nutzt).
        var dev = new DeviceViewModel(sd.Id, sd.Medium, name, sd.X, sd.Y)
        {
            Typ = sd.Typ,
            LinkId = sd.LinkId
        };

        // zuerst Mode setzen (setzt i.d.R. auch bools für manuelle Logik)
        dev.SoundMode = sd.SoundMode;

        dev.ActiveSummer = sd.ActiveSummer;
        dev.ActiveWinter = sd.ActiveWinter;

        dev.IncludePressure = sd.IncludePressure;
        dev.IncludeSound = sd.IncludeSound;
        dev.SoundCount = sd.SoundCount <= 0 ? 1 : sd.SoundCount;

        // Wenn Quelle/Dämpfer explizit gesetzt sind: diese haben Vorrang (z.B. Global-Gerät kann beides)
        if (sd.SoundIsSource || sd.SoundIsDamper)
        {
            dev.SoundIsSource = sd.SoundIsSource;
            dev.SoundIsDamper = sd.SoundIsDamper;
        }

        dev.Params.Clear();
        if (sd.Params != null)
        {
            foreach (var kv in sd.Params)
                dev.Params[kv.Key] = kv.Value ?? "";
        }

        // Sicherstellen: Oktavband-Keys existieren (Bindings in der Tabelle sollen nie "missing" sein)
        foreach (var hz in SoundMath.OctaveHz)
        {
            if (!dev.Params.ContainsKey($"lw_{hz}")) dev.Params[$"lw_{hz}"] = "";
            if (!dev.Params.ContainsKey($"il_{hz}")) dev.Params[$"il_{hz}"] = "";
            if (!dev.Params.ContainsKey($"lwe_{hz}")) dev.Params[$"lwe_{hz}"] = "";
        }

        dev.NotifyParamsChanged();

        // wichtig: Event-Handling (sonst kein Auto-Recalc bei Änderungen)
        dev.PropertyChanged += Device_PropertyChanged;

        return dev;
    }

    private void ApplySoundDtoToExistingDevice(DeviceViewModel target, DeviceDto sd)
    {
        // Schutz gegen doppelte Handler
        target.PropertyChanged -= Device_PropertyChanged;

        if (!string.IsNullOrWhiteSpace(sd.Name))
            target.Name = sd.Name.Trim();

        target.Typ = sd.Typ;

        // LinkId (falls später für Sync/Mapping genutzt)
        target.LinkId = sd.LinkId;

        target.SoundMode = sd.SoundMode;

        target.ActiveSummer = sd.ActiveSummer;
        target.ActiveWinter = sd.ActiveWinter;

        target.IncludePressure = sd.IncludePressure;
        target.IncludeSound = sd.IncludeSound;
        target.SoundCount = sd.SoundCount <= 0 ? 1 : sd.SoundCount;

        if (sd.SoundIsSource || sd.SoundIsDamper)
        {
            target.SoundIsSource = sd.SoundIsSource;
            target.SoundIsDamper = sd.SoundIsDamper;
        }

        target.Params.Clear();
        if (sd.Params != null)
        {
            foreach (var kv in sd.Params)
                target.Params[kv.Key] = kv.Value ?? "";
        }

        // Sicherstellen: Oktavband-Keys existieren
        foreach (var hz in SoundMath.OctaveHz)
        {
            if (!target.Params.ContainsKey($"lw_{hz}")) target.Params[$"lw_{hz}"] = "";
            if (!target.Params.ContainsKey($"il_{hz}")) target.Params[$"il_{hz}"] = "";
        }

        target.NotifyParamsChanged();
        target.PropertyChanged += Device_PropertyChanged;
    }

    private void ApplySoundFromProject(ProjectDto dto)
    {
        // 1) Manuelle Geräte entfernen (und sauber abmelden)
        foreach (var d in ManualSoundDevices)
            d.PropertyChanged -= Device_PropertyChanged;

        ManualSoundDevices.Clear();

        if (dto.ManualSoundDevices != null)
        {
            foreach (var sd in dto.ManualSoundDevices)
                ManualSoundDevices.Add(CreateSoundDeviceVm(sd));
        }

        // _nextManualSoundId so setzen, dass neue manuelle IDs garantiert frei sind
        // (wir nehmen die kleinste ID und gehen weiter nach unten)
        if (ManualSoundDevices.Count > 0)
        {
            var minId = ManualSoundDevices.Min(d => d.Id);
            _nextManualSoundId = Math.Min(_nextManualSoundId, minId - 1);
        }
        else
        {
            _nextManualSoundId = Math.Min(_nextManualSoundId, -1);
        }

        // Eigene Reihenfolge der Schallkette (Apparate und Zusatzzeilen sind jetzt geladen)
        ApplySoundOrderDto(dto.SoundOrder);

        // 2) Global-Geräte sicherstellen und dann aus DTO befüllen
        EnsureGlobalSoundDevices();

        if (dto.GlobalSoundDevices == null || dto.GlobalSoundDevices.Count == 0)
            return; // alte Projekte -> bleiben bei Defaults

        foreach (var sd in dto.GlobalSoundDevices)
        {
            // zuerst nach ID matchen, sonst fallback nach Medium
            var target =
                GlobalSoundDevices.FirstOrDefault(g => g.Id == sd.Id) ??
                GlobalSoundDevices.FirstOrDefault(g => g.Medium == sd.Medium);

            if (target == null) continue;

            ApplySoundDtoToExistingDevice(target, sd);
        }

        // 3) Grenzwert
        SoundGrenzwert = dto.SoundGrenzwert;

        // 4) Referenzraum-Parameter (Phase 2)
        ApplySoundRoomDto(dto.SoundRoom);
    }

    public void ApplyProjectDto(ProjectDto dto, bool recalc = true)
    {
        _suppressRecalc = true;
        try
        {
            // WRG / UI-Inputs
            WrgEnabled = dto.WrgEnabled;
            SelectedWrgTyp = dto.SelectedWrgTyp;
            WrgEpsT_text = dto.WrgEpsT_text ?? "75";
            WrgEpsX_text = dto.WrgEpsX_text ?? "0";
            UseWinter = dto.UseWinter;

            FrostschutzEnabled = dto.FrostschutzEnabled;
            FrostLimit_C_text = dto.FrostLimit_C_text ?? "3.0";

            // DuctLoss (Druckverlusttabelle) aus Projekt übernehmen
            if (dto.DuctLoss is not null)
            {
                DuctLoss.AirTempC = dto.DuctLoss.AirTempC;
                DuctLoss.LadeViskositaet(dto.DuctLoss.KinematicViscosityMm2s, dto.DuctLoss.AutoViscosity);
                DuctLoss.FullLoadHoursHPerA = dto.DuctLoss.FullLoadHoursHPerA;
                DuctLoss.WrgDpPa = dto.DuctLoss.WrgDpPa;
                DuctLoss.IncludeApparate = dto.DuctLoss.IncludeApparate;

                // Gespeicherte Zeilennummer → Zeile: Die Stränge des hydraulischen Abgleichs nennen
                // ihre Teilstrecken mit den Nummern, die beim Speichern galten.
                var gespeichertSupply = new List<(int nr, DuctSegmentViewModel zeile)>();
                var gespeichertExhaust = new List<(int nr, DuctSegmentViewModel zeile)>();

                DuctLoss.SupplySegments.Clear();
                foreach (var s in dto.DuctLoss.Supply)
                {
                    var vm = new DuctSegmentViewModel
                    {
                        Nr = s.Nr,
                        VdotM3h = s.VdotM3h,
                        ItemType = s.ItemType,
                        WidthM = s.WidthM,
                        HeightM = s.HeightM,
                        DiameterM = s.DiameterM,
                        Material = s.Material,
                        LengthM = s.LengthM,
                        ZetaSum = s.ZetaSum,
                        DeviceDpPa = s.DeviceDpPa,
                        Label = s.Label ?? "",
                        IsFromLeitungsnetz = s.IsFromLeitungsnetz
                    };
                    // Wichtig: Rauheit nach Material setzen, damit Auto-Update sie nicht überschreibt
                    vm.RoughnessMm = s.RoughnessMm;
                    // Volumenstrom-Automatik wie gespeichert (ältere Projekte: Regel beim Setzen von V̇)
                    if (s.AutoVdot is bool auto) vm.AutoVdot = auto;
                    DuctLoss.SupplySegments.Add(vm);
                    gespeichertSupply.Add((s.Nr, vm));
                }

                DuctLoss.ExhaustSegments.Clear();
                foreach (var s in dto.DuctLoss.Exhaust)
                {
                    var vm = new DuctSegmentViewModel
                    {
                        Nr = s.Nr,
                        VdotM3h = s.VdotM3h,
                        ItemType = s.ItemType,
                        WidthM = s.WidthM,
                        HeightM = s.HeightM,
                        DiameterM = s.DiameterM,
                        Material = s.Material,
                        LengthM = s.LengthM,
                        ZetaSum = s.ZetaSum,
                        DeviceDpPa = s.DeviceDpPa,
                        Label = s.Label ?? "",
                        IsFromLeitungsnetz = s.IsFromLeitungsnetz

                    };
                    vm.RoughnessMm = s.RoughnessMm;
                    // Volumenstrom-Automatik wie gespeichert (ältere Projekte: Regel beim Setzen von V̇)
                    if (s.AutoVdot is bool auto) vm.AutoVdot = auto;
                    DuctLoss.ExhaustSegments.Add(vm);
                    gespeichertExhaust.Add((s.Nr, vm));
                }

                DuctLoss.RecalcAll();

                // Hydraulischer Abgleich laden
                DuctLoss.HydraulicBalancing.SupplyStraenge.Clear();
                foreach (var s in dto.DuctLoss.HydraulicSupply)
                {
                    var strang = new HydraulicStrangViewModel
                    {
                        Name = s.Name,
                        SegmentNrsText = StrangNrsNachLaden(s.SegmentNrsText, gespeichertSupply),
                    };
                    DuctLoss.HydraulicBalancing.SupplyStraenge.Add(strang);
                }

                DuctLoss.HydraulicBalancing.ExhaustStraenge.Clear();
                foreach (var s in dto.DuctLoss.HydraulicExhaust)
                {
                    var strang = new HydraulicStrangViewModel
                    {
                        Name = s.Name,
                        SegmentNrsText = StrangNrsNachLaden(s.SegmentNrsText, gespeichertExhaust),
                    };
                    DuctLoss.HydraulicBalancing.ExhaustStraenge.Add(strang);
                }

                DuctLoss.HydraulicBalancing.Recalc();
            }
            else
            {
                // altes Projekt / neues Projekt ohne DuctLoss -> sauber zurücksetzen
                DuctLoss.ResetToDefault();
            }
            // Devices
            Devices.Clear();

            int maxId = 0;

            if (dto.Devices != null)
            {
                foreach (var dd in dto.Devices)
                {
                    maxId = Math.Max(maxId, dd.Id);

                    var dev = new DeviceViewModel(dd.Id, dd.Medium, dd.Name, dd.X, dd.Y)
                    {
                        Typ = dd.Typ,
                        LinkId = dd.LinkId,
                        CustomSymbolId = dd.CustomSymbolId
                    };

                    // Maße immer aus dem Typ ableiten (nie user-editierbar) — so übernehmen
                    // auch bestehende Projekte die an die Schema-Symbole angepassten Slot-Maße.
                    // Vertikale Ausrichtung wird beim abschliessenden RequestSnap korrigiert.
                    dev.Width = Config.SchemaLayout.GetDeviceWidth(dd.Typ);
                    dev.Height = Config.SchemaLayout.GetDeviceHeight(dd.Typ);

                    // Saison-Aktivierung (Sommer/Winter)
                    dev.ActiveSummer = dd.ActiveSummer;
                    dev.ActiveWinter = dd.ActiveWinter;
                    dev.IncludePressure = dd.IncludePressure;
                    dev.IncludeSound = dd.IncludeSound;
                    dev.SoundIsSource = dd.SoundIsSource;
                    dev.SoundIsDamper = dd.SoundIsDamper;
                    dev.SoundCount = dd.SoundCount <= 0 ? 1 : dd.SoundCount;
                    dev.SoundMode = dd.SoundMode;

                    dev.RegelTyp = dd.RegelTyp ?? "";

                    // Params übernehmen (nicht löschen!)
                    dev.Params.Clear();

                    if (dd.Params != null)
                    {
                        foreach (var kv in dd.Params)
                            dev.Params[kv.Key] = kv.Value ?? "";
                    }
                    dev.ParamsSummer.Clear();
                    dev.ParamsWinter.Clear();

                    if (dd.ParamsSummer != null)
                    {
                        foreach (var kv in dd.ParamsSummer)
                            dev.ParamsSummer[kv.Key] = kv.Value ?? "";
                    }
                    if (dd.ParamsWinter != null)
                    {
                        foreach (var kv in dd.ParamsWinter)
                            dev.ParamsWinter[kv.Key] = kv.Value ?? "";
                    }

                    // --- Migration: überholte Standardwerte (z. B. Dampfenthalpie) ersetzen ---
                    Utilities.ApparatUtilities.MigrateLegacyParams(dev.Typ, dev.Params);
                    Utilities.ApparatUtilities.MigrateLegacyParams(dev.Typ, dev.ParamsSummer);
                    Utilities.ApparatUtilities.MigrateLegacyParams(dev.Typ, dev.ParamsWinter);

                    // --- Migration: Umluftanteil (uml_pct) war früher saisonal, ist jetzt global ---
                    if (dev.Typ == ApparatTyp.Mischbox)
                    {
                        // Wenn in den saisonalen Dicts vorhanden -> in Params übernehmen
                        string? v = null;

                        if (dev.ParamsWinter.TryGetValue("uml_pct", out var vw) && !string.IsNullOrWhiteSpace(vw))
                            v = vw;
                        else if (dev.ParamsSummer.TryGetValue("uml_pct", out var vs) && !string.IsNullOrWhiteSpace(vs))
                            v = vs;

                        if (!string.IsNullOrWhiteSpace(v))
                            dev.Params["uml_pct"] = v;

                        // saisonale Keys entfernen, damit es künftig eindeutig ist
                        dev.ParamsWinter.Remove("uml_pct");
                        dev.ParamsSummer.Remove("uml_pct");
                    }

                    // Defaults für fehlende Keys ergänzen
                    if (APPARAT_FELDER.TryGetValue(dev.Typ, out var defs))
                    {
                        foreach (var def in defs)
                        {
                            if (!dev.Params.ContainsKey(def.Key))
                                dev.Params[def.Key] = def.DefaultValue ?? "";
                        }
                    }

                    dev.NotifyParamsChanged();
                    Devices.Add(dev);
                }
            }
            // Ältere Stände: Das Schema war schmaler, Zu- und Abluft stünden links des Geräts.
            RueckeAlteLagenNachRechts(dto.RoomLinks);

            // Ältere Stände: Der Schalldämpfer war ohne Grösse und liegt auf seinem Nachbarn.
            EntzerreVerdeckteSchalldaempfer();

            _nextId = maxId + 1;
            SelectedDevice = null;
            UmluftIssuesText = "";
            // Schall (Global + Manuell) aus Projekt übernehmen
            ApplySoundFromProject(dto);

            // Regeltechnik – allgemeine Funktionen laden
            ReglNachtAuskuehlung = dto.ReglNachtAuskuehlung;
            ReglCo2Steuerung = dto.ReglCo2Steuerung;
            ReglVav = dto.ReglVav;
            ReglKvr = dto.ReglKvr;
            ReglWrgSteuerung = dto.ReglWrgSteuerung;
            ReglFrostschutzSteuerung = dto.ReglFrostschutzSteuerung;
            ReglBedarfsgefuehrt = dto.ReglBedarfsgefuehrt;
            ReglAnwesenheit = dto.ReglAnwesenheit;
            ReglBetriebsart = dto.ReglBetriebsart ?? "";
            ReglBrandfall = dto.ReglBrandfall;
            ReglFreigabeNachlauf = dto.ReglFreigabeNachlauf;
        }
        finally
        {
            _suppressRecalc = false;
        }

        RequestSnap();

        if (recalc) RequestRecalc();

        DevicesView?.Refresh();
        RecalcSound();
        OnRegeltechnikStateChanged();
        LoadRoomLinksFromDto(dto);
    }

    private List<IoPointDto> IoPointsToDto()
    {
        return IoPoints.Select(p => new IoPointDto
        {
            Id = p.Id,
            Name = p.Name,
            Type = p.Type,
            Placement = p.Placement,
            AttachedSchemaDeviceId = p.AttachedDeviceId,
            SignalType = p.SignalType,
            Unit = p.Unit,
            Funktion = p.Funktion,
            IoEntryReferenceId = p.IoEntryReferenceId,
            HasManualPosition = p.HasManualPosition ? true : null,
            ManualOffsetX = p.HasManualPosition ? p.ManualOffsetX : null,
            ManualOffsetY = p.HasManualPosition ? p.ManualOffsetY : null,
        }).ToList();
    }

    private void ApplyIoPointsFromDto(List<IoPointDto>? dtos)
    {
        IoPoints.Clear();

        if (dtos == null || dtos.Count == 0)
            return;

        foreach (var dto in dtos)
        {
            var vm = new IoPointViewModel
            {
                Id = dto.Id,
                Name = dto.Name,
                Type = dto.Type,
                Placement = dto.Placement,
                AttachedDeviceId = dto.AttachedSchemaDeviceId,
                SignalType = dto.SignalType,
                Unit = dto.Unit,
                Funktion = dto.Funktion,
                IoEntryReferenceId = dto.IoEntryReferenceId,
                HasManualPosition = dto.HasManualPosition ?? false,
                ManualOffsetX = dto.ManualOffsetX ?? 0,
                ManualOffsetY = dto.ManualOffsetY ?? 0,
            };
            IoPoints.Add(vm);
        }

        // Repair IoEntry IDs so that loaded IoPoints reconnect to their IoEntries.
        // After project load the IoList is regenerated with fresh GUIDs; we restore the
        // saved IoEntryReferenceId into the matching IoEntry, matched by Tag == Name.
        // NOTE: This match is stable as long as the IoPoint's Name equals the IoEntry's Tag.
        // If the user renames an IoPoint independently in a future feature, a dedicated
        // IoEntryId field on the DTO should be used instead of name-matching.
        foreach (var point in IoPoints.Where(p => p.IoEntryReferenceId.HasValue))
        {
            var matchingEntry = IoList.FirstOrDefault(e => e.Tag == point.Name);
            if (matchingEntry != null)
                matchingEntry.Id = point.IoEntryReferenceId!.Value;
        }

        // Frostschutzthermostate gehören nie in die Abluft/Fortluft → dort entfernen.
        RemoveFrostThermostatsOnExhaust();

        // Altbestände aus lange fortgeführten Projekten bereinigen: doppelte IO-Punkte
        // (gleicher IO-Listen-Tag) auf einen zusammenführen — z. B. mehrere Frostschutzthermostate.
        RemoveDuplicateIoPointsByTag();

        RebuildAllIoPointPositions();
        IoPointsCanvasView?.Refresh();
    }
}
