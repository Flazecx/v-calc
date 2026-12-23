using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Wpf.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    private bool _suppressUmlSync;

    public sealed record UmluftLinkVM(string LinkId, double X1, double Y1, double X2, double Y2);
    public ObservableCollection<UmluftLinkVM> UmluftLinks { get; } = new();

    public void RebuildUmluftLinks()
    {
        UmluftLinks.Clear();

        var groups = Devices
            .Where(d =>
                (d.Typ == ApparatTyp.Mischbox || d.Typ == ApparatTyp.UmluftAbgriff) &&
                !string.IsNullOrWhiteSpace(d.LinkId))
            .GroupBy(d => d.LinkId!);


        foreach (var g in groups)
        {
            var dst = g.FirstOrDefault(d => d.Typ == ApparatTyp.Mischbox);
            if (dst == null) continue;
            // Mischbox hängt am ZUL-Track → wenn ZUL ausgeblendet ist, keine Links zeichnen
            if (!ShowZulDevices) continue;

            // Saison-aktiv? (sonst Link, obwohl Gerät ausgeblendet/„off“ ist)
            var isActive = UseWinter ? dst.ActiveWinter : dst.ActiveSummer;
            if (!isActive) continue;

            // Optional: wenn ganze Spur ausgeblendet ist, keine Links zeichnen
            if (!ShowAblDevices && !ShowZulDevices) continue;

            // Vertikale "Connector"-Linien: Mischbox -> Abluftspur und Mischbox -> Zuluftspur
            var x = dst.X + dst.Width / 2.0;
            var yTopEdge = dst.Y;
            var yBottomEdge = dst.Y + dst.Height;

            var yAbl = GetLimit(Medium.Abluft).YLine;
            var yZul = GetLimit(Medium.Zuluft).YLine;

            if (ShowAblDevices)
                UmluftLinks.Add(new UmluftLinkVM(g.Key, x, yTopEdge, x, yAbl));

            if (ShowZulDevices)
                UmluftLinks.Add(new UmluftLinkVM(g.Key, x, yBottomEdge, x, yZul));
        }
    }
    internal DeviceViewModel? FindUmluftPartner(DeviceViewModel d)
    {
        if (string.IsNullOrWhiteSpace(d.LinkId)) return null;

        var isUml = d.Typ == ApparatTyp.UmluftAbgriff || d.Typ == ApparatTyp.Mischbox;
        if (!isUml) return null;

        var otherTyp = d.Typ == ApparatTyp.UmluftAbgriff
            ? ApparatTyp.Mischbox
            : ApparatTyp.UmluftAbgriff;

        return Devices.FirstOrDefault(x =>
            x != d &&
            x.Typ == otherTyp &&
            x.LinkId == d.LinkId);
    }
    private void AddUmluftPairInternal()
    {
        var linkId = $"UML{NextUmlIndex()}";

        var limAbl = GetLimit(Medium.Abluft);
        var x = limAbl.XMin + 40;

        var src = new DeviceViewModel(_nextId++, Medium.Abluft, $"Umluft-Abgriff {linkId}", x, 0)
        {
            Typ = ApparatTyp.UmluftAbgriff,
            LinkId = linkId
        };
        InitParamsFromDefaults(src);

        // Neu: Kontext + Summary sofort sauber
        src.UseWinterContext = UseWinter;
        src.NotifyParamsChanged();

        Devices.Add(src);

        var mix = new DeviceViewModel(_nextId++, Medium.Zuluft, $"Mischbox {linkId}", x, 0)
        {
            Typ = ApparatTyp.Mischbox,
            LinkId = linkId
        };
        InitParamsFromDefaults(mix);

        // Neu: Kontext + Summary sofort sauber
        mix.UseWinterContext = UseWinter;
        mix.NotifyParamsChanged();

        Devices.Add(mix);

        // Sync: Abgriff folgt Mischbox (X/Season/Active Flags, je nach deiner Sync-Logik)
        SyncUmluftFromMischbox(mix);

        // Neu: UX – direkt selektieren
        SelectedDevice = mix;

        RequestSnap();
        RequestRecalc();
        DevicesView?.Refresh();

        LastAddedDevice = mix;
    }

    [RelayCommand] private void AddUml()
    {
        AddUmluftPairInternal();
    }
    private int NextUmlIndex()
    {
        var max = Devices
            .Where(d => !string.IsNullOrWhiteSpace(d.LinkId) &&
                        d.LinkId.StartsWith("UML", StringComparison.Ordinal))
            .Select(d =>
            {
                var s = d.LinkId!.Substring(3); // nach "UML"
                return int.TryParse(s, out var n) ? n : 0;
            })
            .DefaultIfEmpty(0)
            .Max();

        return max + 1;
    }
    private void SyncUmluftFromMischbox(DeviceViewModel mix)
    {
        if (_suppressUmlSync) return;
        if (mix.Typ != ApparatTyp.Mischbox) return;
        if (string.IsNullOrWhiteSpace(mix.LinkId)) return;

        var tap = Devices.FirstOrDefault(d =>
            d.Typ == ApparatTyp.UmluftAbgriff &&
            !string.IsNullOrWhiteSpace(d.LinkId) &&
            d.LinkId == mix.LinkId);

        if (tap is null) return;

        try
        {
            _suppressUmlSync = true;

            // X synchronisieren: Tap wird auf denselben "Stations-X" gesetzt (Center-to-Center)
            var stationX = mix.X + mix.Width / 2.0;
            tap.X = stationX - tap.Width / 2.0;

            // Aktiv/Deaktiv pro Saison: Mischbox ist Master
            tap.ActiveSummer = mix.ActiveSummer;
            tap.ActiveWinter = mix.ActiveWinter;

            // Tap sauber auf Spur zentrieren
            SnapDeviceToTrack(tap);
        }
        finally
        {
            _suppressUmlSync = false;
        }
    }

}
