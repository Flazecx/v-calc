using Lueftungstool.Wpf.Services.Regeltechnik;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.Linq;
using static Lueftungstool.Wpf.Services.Pruefung.ProjektPruefungService;

namespace Lueftungstool.Wpf.Services.Pruefung;

/// <summary>
/// Projiziert den aktuellen App-Zustand (Anlagen-Tabs, Raumbuch, Projektinfo)
/// in die WPF-freien Eingabedaten der <see cref="ProjektPruefungService"/>.
/// Eine Wahrheit für das Prüfbericht-Panel UND den PDF-Block.
/// </summary>
public static class ProjektPruefDatenFactory
{
    public static ProjektPruefDaten Build(
        IReadOnlyList<AnlageContentVm> anlagen,
        RoomsViewModel rooms,
        AnlagenInfoViewModel anlagenInfo)
    {
        var anlagenDaten = anlagen.Select(BuildAnlage).ToList();

        var raeume = rooms.Rooms
            .Select(r => new RaumPruefDaten(r.Name, r.Nutzung, r.Area_m2, r.Persons,
                LuftratenFehlen: !string.IsNullOrEmpty(r.LuftratenWarningText),
                RoomVolume_m3: r.RoomVolume_m3,
                Ach_1h: r.Ach_1h))
            .ToList();

        return new ProjektPruefDaten(
            anlagenDaten,
            raeume,
            rooms.AirflowBalanceDelta_m3h,
            rooms.HasAirflowBalanceWarning,
            rooms.PressureTendencyLabel,
            rooms.TransferChainImbalance_m3h,
            rooms.HasTransferChainImbalance,
            anlagenInfo.Sachbearbeiter,
            anlagenInfo.AnlagenStandort);
    }

    private static AnlagenPruefDaten BuildAnlage(AnlageContentVm tab)
    {
        var schema = tab.Anlage.Schema;

        var kondensation = schema.Devices
            .Where(d => !string.IsNullOrWhiteSpace(d.CondensationWarning))
            .Select(d => new KondensatEintrag(
                string.IsNullOrWhiteSpace(d.Name) ? d.RefKey : d.Name,
                d.CondensationWarning!))
            .ToList();

        var wasserseite = schema.Devices
            .Where(d => !string.IsNullOrWhiteSpace(d.WasserseiteHinweis))
            .Select(d => new KondensatEintrag(
                string.IsNullOrWhiteSpace(d.Name) ? d.RefKey : d.Name,
                d.WasserseiteHinweis!))
            .ToList();

        // MSRL frisch über den Service berechnen — die ObservableCollection im
        // Schema ist nur nach NotifyMsrlSummaryChanged aktuell (on-demand-Prüfung).
        var msrlRows = schema.RegeltechnikRows
            .Select(r => new MsrlRecommendationService.Row(r.Device.Typ, r.DisplayName, r.HasRegelTyp))
            .ToList();
        var msrl = MsrlRecommendationService.Build(
            msrlRows,
            schema.WrgEnabled,
            schema.ReglFrostschutzSteuerung,
            schema.ReglWrgSteuerung,
            schema.ReglCo2Steuerung,
            schema.ReglVav,
            schema.ReglBrandfall,
            schema.ReglBetriebsart);

        return new AnlagenPruefDaten(
            tab.Anlage.AnlageId,
            tab.Anlage.Name,
            kondensation,
            schema.RefRoomStatus,
            schema.SoundGrenzwert,
            schema.RefRoomLpA,
            msrl,
            schema.UmluftIssuesText ?? string.Empty,
            schema.HasVdotFallbackWarning,
            schema.VdotFallbackWarningText ?? string.Empty,
            schema.WrgFrostActive,
            string.IsNullOrEmpty(schema.WrgFrostText) ? schema.WrgStatusText ?? string.Empty : schema.WrgFrostText,
            schema.EnergyReport.EigeneWerteText ?? string.Empty,
            schema.WrgBilanzText ?? string.Empty,
            schema.WrgEpsBegrenzt,
            schema.WrgEnabled && schema.WrgEpsT_Fehlt,
            schema.SollwertKonfliktText,
            wasserseite);
    }
}
