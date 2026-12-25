using System;
using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Models.History;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    /// <summary>
    /// IDs der Datenpunkte eines Apparats, der gerade durch «Rückgängig» zurückkommt, nach ihrer
    /// Kennung. So finden Anpassungen des Anwenders an einem Datenpunkt wieder zu ihm.
    /// </summary>
    private Dictionary<string, Guid>? _zurueckgeholteIoIds;

    /// <summary>
    /// Löscht einen Apparat – bei einem Umluft-Paar beide – und holt ihn auf Wunsch zurück: am
    /// selben Platz, mit seinen Werten, IO-Punkten und seiner Stelle in der Schallkette. Steht
    /// dort inzwischen ein anderer Apparat, rücken die Nachbarn zur Seite.
    /// </summary>
    private sealed class ApparatLoeschung : IChange
    {
        private readonly SchemaViewModel _schema;
        private readonly DeviceViewModel _apparat;
        private readonly DeviceViewModel? _partner;

        // Stand vor dem Löschen; bei jedem Löschen (auch bei «Wiederholen») neu aufgenommen
        private List<(int Platz, DeviceViewModel Apparat, List<IoPointViewModel> Punkte)> _entfernt = new();
        private Dictionary<string, Guid> _ioIds = new();
        private Dictionary<Medium, List<int>> _schallReihenfolge = new();

        public ApparatLoeschung(SchemaViewModel schema, DeviceViewModel apparat, DeviceViewModel? partner)
        {
            _schema = schema;
            _apparat = apparat;
            _partner = partner;
            Description = partner is null
                ? $"Apparat «{apparat.Name}» gelöscht"
                : $"Umluft-Paar «{apparat.Name}» und «{partner.Name}» gelöscht";
        }

        public string Description { get; }

        public void Apply()
        {
            var betroffen = new[] { _apparat, _partner }.OfType<DeviceViewModel>().ToList();
            var ids = betroffen.Select(d => d.Id).ToHashSet();

            _entfernt = betroffen
                .Select(d => (
                    Platz: _schema.Devices.IndexOf(d),
                    Apparat: d,
                    Punkte: _schema.IoPoints.Where(p => p.AttachedDeviceId == d.Id).ToList()))
                .Where(e => e.Platz >= 0)
                .OrderBy(e => e.Platz)
                .ToList();

            _ioIds = new Dictionary<string, Guid>(StringComparer.Ordinal);
            foreach (var eintrag in _schema.IoList.Where(e => e.SourceDeviceId is int id && ids.Contains(id)))
                _ioIds.TryAdd(eintrag.SourceKey ?? eintrag.Tag, eintrag.Id);

            _schallReihenfolge = _schema._soundCustomOrder
                .Where(e => e.Value.Any(ids.Contains))
                .ToDictionary(e => e.Key, e => e.Value.ToList());

            if (_schema.SelectedDevice is { } gewaehlt && betroffen.Contains(gewaehlt))
                _schema.SelectedDevice = null;

            foreach (var d in betroffen)
                _schema.RemoveIoPointsForDevice(d.Id);
            foreach (var d in betroffen)
                _schema.Devices.Remove(d);

            Aktualisieren();
        }

        public void Revert()
        {
            VergibFreieVerbindung();

            _schema._zurueckgeholteIoIds = _ioIds;
            try
            {
                foreach (var (platz, apparat, punkte) in _entfernt)
                {
                    // Die Punkte vor dem Apparat: Beim Einfügen gleicht das Schema I/O-Liste und
                    // Punkte ab und findet sie dann vor, statt neue anzulegen.
                    foreach (var punkt in punkte.Where(p => !_schema.IoPoints.Contains(p)))
                        _schema.IoPoints.Add(punkt);

                    _schema.Devices.Insert(Math.Min(platz, _schema.Devices.Count), apparat);
                    _schema.SchaffePlatzFuerZurueckgeholten(apparat);
                    _schema.RebuildIoPointPositionsForDevice(apparat);
                }
            }
            finally
            {
                _schema._zurueckgeholteIoIds = null;
            }

            foreach (var (medium, reihenfolge) in _schallReihenfolge)
                _schema._soundCustomOrder[medium] = reihenfolge.ToList();
            if (_schallReihenfolge.Count > 0)
            {
                _schema.RecalcSound();
                _schema.NotifySoundOrderChanged();
            }

            _schema.SelectedDevice = _apparat;
            Aktualisieren();
        }

        /// <summary>
        /// Wurde inzwischen ein neues Umluft-Paar mit derselben Nummer angelegt, bekommt das
        /// zurückgeholte eine freie – sonst wären vier Apparate miteinander verbunden.
        /// </summary>
        private void VergibFreieVerbindung()
        {
            if (string.IsNullOrWhiteSpace(_apparat.LinkId)
                || _schema.Devices.All(d => d.LinkId != _apparat.LinkId))
                return;

            var frei = $"UML{_schema.NextUmlIndex()}";
            _apparat.LinkId = frei;
            if (_partner is not null)
                _partner.LinkId = frei;
        }

        private void Aktualisieren()
        {
            _schema.RequestSnap();
            _schema.RequestRecalc();
            _schema.DevicesView?.Refresh();
        }
    }
}
