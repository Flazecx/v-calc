using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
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

            if (ShowAblDevices)
            {
                var (x, yKlappe, yAbluft) = UmluftLinie(dst);
                UmluftLinks.Add(new UmluftLinkVM(g.Key, x, yKlappe, x, yAbluft));
            }
        }
    }

    /// <summary>
    /// Die Umluftlinie einer Mischbox. Die Mischbox sitzt auf der Zuluft, ihre zweite Klappe zeigt
    /// zur Abluft. Dort tritt die Umluft ein: Die Linie führt von der Achse dieser Klappe senkrecht
    /// zur Abluftspur. <paramref name="symbolRand"/> ist der Rand, mit dem das Symbol im Apparat
    /// gezeichnet wird – im Schema <see cref="SymbolRandImSchema"/>, im DXF keiner.
    /// </summary>
    internal (double X, double YKlappe, double YAbluft) UmluftLinie(
        DeviceViewModel mischbox, double symbolRand = SymbolRandImSchema)
    {
        const double achse = Services.Schema.HvacSchemaSymbols.MischboxUmluftAchse;
        var kasten = MischboxKasten(mischbox, symbolRand);
        double x = kasten.Left + kasten.Width * (mischbox.IsFlowReversed ? 1 - achse : achse);
        return (x, UmluftVonUnten ? kasten.Bottom : kasten.Top, GetLimit(Medium.Abluft).YLine);
    }

    /// <summary>
    /// Liegt die Abluft im Schema unter der Zuluft? Dann tritt die Umluft von unten in die
    /// Mischbox, und ihr Symbol steht kopf.
    /// </summary>
    internal bool UmluftVonUnten => GetLimit(Medium.Abluft).YLine > GetLimit(Medium.Zuluft).YLine;

    internal const double SymbolRandImSchema = 2.0; // Rand des Symbols im Apparat, wie ihn das Schema zeichnet

    /// <summary>Fläche, die das Symbol der Mischbox auf dem Blatt einnimmt.</summary>
    private static System.Windows.Rect MischboxKasten(DeviceViewModel mischbox, double symbolRand = SymbolRandImSchema)
        => Services.Schema.HvacSymbolRenderer.TransformViewBoxBounds(
            Services.Schema.HvacSymbolGeometry.GetSymbol(ApparatTyp.Mischbox, mischbox.Bauart),
            new System.Windows.Rect(mischbox.X + symbolRand, mischbox.Y + symbolRand,
                Math.Max(1, mischbox.Width - 2 * symbolRand), Math.Max(1, mischbox.Height - 2 * symbolRand)));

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
    /// <summary>
    /// Legt ein verbundenes Umluft-Paar an. Die Umluftklappe kommt an den Anfang der Zuluft, vor die
    /// Register: Dort wird gemischt, bevor die Luft behandelt wird. Der Abgriff steht in der Abluft
    /// an derselben Stelle, in Luftrichtung also nach deren Apparaten. Was dort steht, rückt nach
    /// rechts; die Reihenfolge der vorhandenen Apparate bleibt gleich.
    /// <para>
    /// Reicht eine Spur dafür nicht, kommt das Paar an den nächsten freien Platz der Zuluft.
    /// </para>
    /// </summary>
    private void AddUmluftPairInternal()
    {
        var linkId = $"UML{NextUmlIndex()}";
        var gap = Config.SchemaLayout.DeviceGap;

        double breiteKlappe = Config.SchemaLayout.GetDeviceWidth(ApparatTyp.Mischbox);
        double breiteAbgriff = Config.SchemaLayout.GetDeviceWidth(ApparatTyp.UmluftAbgriff);
        double versatz = (breiteKlappe - breiteAbgriff) / 2.0; // der Abgriff steht mittig über der Klappe

        // Vorn in der Zuluft – hinter einem schon vorhandenen Umluft-Paar, das dabei stehen bleibt.
        double x = ErsterPlatz(Medium.Zuluft, breiteKlappe);
        var vorhandene = Devices
            .Where(d => d.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff)
            .ToList();
        if (vorhandene.Count > 0)
            x = Math.Max(x, vorhandene.Max(d => d.X + d.Width) + gap + Math.Abs(versatz));

        var zuluft = PlanePlatz(Medium.Zuluft, x, breiteKlappe);
        var abluft = PlanePlatz(Medium.Abluft, x + versatz, breiteAbgriff);
        if (zuluft is not null && abluft is not null)
        {
            double rechtsVorher = Devices.Count > 0 ? Devices.Max(d => d.X + d.Width) : 0;

            foreach (var (apparat, neuesX) in zuluft.Concat(abluft))
                apparat.X = neuesX;

            // Umschloss das Gehäuse die Apparate bisher, wächst es mit – sonst ragte der letzte
            // Apparat nach dem Nachrücken aus dem Gerät.
            WeiteGeraetRahmenNachRechts(rechtsVorher);
        }
        else
        {
            x = GetNextXFor(Medium.Zuluft, breiteKlappe);
        }

        var src = new DeviceViewModel(_nextId++, Medium.Abluft, $"Umluft-Abgriff {linkId}", x + versatz, 0)
        {
            Typ = ApparatTyp.UmluftAbgriff,
            LinkId = linkId,
            Width = breiteAbgriff,
            Height = Config.SchemaLayout.GetDeviceHeight(ApparatTyp.UmluftAbgriff),
        };
        InitParamsFromDefaults(src);

        // Neu: Kontext + Summary sofort sauber
        src.UseWinterContext = UseWinter;
        src.NotifyParamsChanged();

        Devices.Add(src);

        var mix = new DeviceViewModel(_nextId++, Medium.Zuluft, $"Umluftklappe {linkId}", x, 0)
        {
            Typ = ApparatTyp.Mischbox,
            LinkId = linkId,
            Width = breiteKlappe,
            Height = Config.SchemaLayout.GetDeviceHeight(ApparatTyp.Mischbox),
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

    /// <summary>
    /// Verbindet Umluftklappen und Umluft-Abgriffe, die noch keine Verbindung tragen, in der
    /// Reihenfolge der Apparateliste zu Paaren. Gemischt wird nur in einem verbundenen Paar.
    /// <para>
    /// Aufgerufen nach dem Aufbau einer Kette durch den Assistenten oder aus einer Vorlage:
    /// Dort entstehen die beiden Apparate einzeln über den normalen Weg und kennen einander
    /// nicht. Ein geöffnetes Projekt wird bewusst nicht nachträglich verbunden – das änderte
    /// seine Ergebnisse stillschweigend. Dort meldet <see cref="ValidateUmluftLinks"/> die
    /// fehlende Verbindung.
    /// </para>
    /// </summary>
    /// <returns>Anzahl der neu verbundenen Paare.</returns>
    internal int PairUnlinkedUmluft()
    {
        var abgriffe = Devices
            .Where(d => d.Typ == ApparatTyp.UmluftAbgriff && d.Medium == Medium.Abluft
                        && string.IsNullOrWhiteSpace(d.LinkId))
            .ToList();
        var klappen = Devices
            .Where(d => d.Typ == ApparatTyp.Mischbox && d.Medium == Medium.Zuluft
                        && string.IsNullOrWhiteSpace(d.LinkId))
            .ToList();

        var paare = Math.Min(abgriffe.Count, klappen.Count);
        for (var i = 0; i < paare; i++)
        {
            var linkId = $"UML{NextUmlIndex()}";
            abgriffe[i].LinkId = linkId;
            klappen[i].LinkId = linkId;

            // Die Umluftklappe führt: Der Abgriff übernimmt ihren Platz und ihre Saison-Häkchen.
            SyncUmluftFromMischbox(klappen[i]);
        }

        return paare;
    }

    /// <summary>
    /// Stehen eine Umluftklappe und ein Umluft-Abgriff unverbunden im Schema? Dann bietet der
    /// Umluft-Hinweis an, sie zu verbinden.
    /// </summary>
    public bool UmluftVerbindbar =>
        Devices.Any(d => d.Typ == ApparatTyp.UmluftAbgriff && d.Medium == Medium.Abluft
                         && string.IsNullOrWhiteSpace(d.LinkId))
        && Devices.Any(d => d.Typ == ApparatTyp.Mischbox && d.Medium == Medium.Zuluft
                            && string.IsNullOrWhiteSpace(d.LinkId));

    /// <summary>
    /// Verbindet auf Wunsch des Anwenders, was unverbunden dasteht. Feldwerte und Plätze bleiben;
    /// ab jetzt wird gemischt, die Ergebnisse ändern sich also.
    /// </summary>
    [RelayCommand]
    private void VerbindeUmluft()
    {
        var paare = PairUnlinkedUmluft();
        if (paare == 0) return;

        ChangeLogService.Instance.Record("Umluft", null,
            paare == 1 ? "Umluft-Paar verbunden" : $"{paare} Umluft-Paare verbunden", tab: "Schema");

        RequestSnap();
        RequestRecalc();
        DevicesView?.Refresh();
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
