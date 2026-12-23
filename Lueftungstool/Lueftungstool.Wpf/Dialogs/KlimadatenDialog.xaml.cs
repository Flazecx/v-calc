using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// Eigene Klimadaten: Standorte eintragen, ändern, löschen und die Werte eines Standorts
/// ins Projekt übernehmen. Die Liste wird beim Schliessen gespeichert.
/// </summary>
public partial class KlimadatenDialog : DialogBase
{
    private readonly MainViewModel? _mainVm;
    private readonly KlimadatenViewModel _vm;
    private readonly ICollectionView _view;
    private string _searchText = "";

    public KlimadatenDialog(MainViewModel? mainVm = null, KlimadatenViewModel? viewModel = null)
    {
        InitializeComponent();
        _mainVm = mainVm;
        _vm = viewModel ?? new KlimadatenViewModel();
        DataContext = _vm;

        _view = CollectionViewSource.GetDefaultView(_vm.Stationen);
        _view.Filter = FilterStation;
    }

    private bool FilterStation(object obj)
    {
        if (obj is not KlimaStation s) return false;
        if (string.IsNullOrWhiteSpace(_searchText)) return true;

        // Neue, noch leere Zeilen bleiben sichtbar, sonst verschwinden sie beim Suchen
        return s.IstLeer
            || s.Name.Contains(_searchText, StringComparison.OrdinalIgnoreCase)
            || s.Land.Contains(_searchText, StringComparison.OrdinalIgnoreCase);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _searchText = SearchBox.Text;
        CommitEdits();
        _view.Refresh();
    }

    private void Hinzufuegen_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        _vm.StationHinzufuegenCommand.Execute(null);

        // Die neue Zeile zeigen und gleich im Feld «Land» zum Tippen bereitstellen
        if (_vm.Selected is not { } neu) return;

        StationenGrid.ScrollIntoView(neu);
        StationenGrid.CurrentCell = new DataGridCellInfo(neu, StationenGrid.Columns[0]);
        StationenGrid.Focus();
        StationenGrid.BeginEdit();
    }

    private void StationenGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UebernehmenButton.IsEnabled = _mainVm is not null && StationenGrid.SelectedItem is KlimaStation;
    }

    private void Uebernehmen_Click(object sender, RoutedEventArgs e)
    {
        if (_mainVm is null) return;
        CommitEdits();
        if (StationenGrid.SelectedItem is not KlimaStation s) return;

        // Nur eingetragene Werte übernehmen; leere Felder lassen das Projekt unverändert
        if (s.TempSommer_Wert is double tS)
            _mainVm.Temperaturen.AulSommer.TC = tS.ToString("0.0", CultureInfo.InvariantCulture);
        if (s.FeuchteSommer_Wert is double rS)
            _mainVm.Temperaturen.AulSommer.RhPercent = rS.ToString("0.#", CultureInfo.InvariantCulture);
        if (s.TempWinter_Wert is double tW)
            _mainVm.Temperaturen.AulWinter.TC = tW.ToString("0.0", CultureInfo.InvariantCulture);
        if (s.FeuchteWinter_Wert is double rW)
            _mainVm.Temperaturen.AulWinter.RhPercent = rW.ToString("0.#", CultureInfo.InvariantCulture);

        if (s.HoeheM_Wert is double hoehe)
            _mainVm.AnlagenInfo.AnlagenHoehe_m = hoehe.ToString("0.#", CultureInfo.InvariantCulture);

        if (!string.IsNullOrWhiteSpace(s.Name))
        {
            _mainVm.AnlagenInfo.AnlagenStandort = s.Name.Trim();
            _mainVm.AnlagenInfo.KlimaStation = s.Anzeigename;
        }

        // Heizgradtage gelten für den Standort und damit für alle Anlagen des Projekts
        if (s.Heizgradtage_Wert is double hgt && hgt > 0)
        {
            foreach (var anlage in _mainVm.Anlagenauslegung.Anlagen)
                anlage.Schema.EnergyReport.Heizgradtage = hgt;
        }

        if (_mainVm.RecalcCommand.CanExecute(null))
            _mainVm.RecalcCommand.Execute(null);

        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>Übernimmt eine noch offene Zelleneingabe in die Zeile.</summary>
    private void CommitEdits()
    {
        StationenGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        StationenGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        CommitEdits();
        try
        {
            _vm.Speichern();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this,
                $"Die Klimadaten konnten nicht gespeichert werden:\n{ex.Message}",
                "Klimadaten", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        base.OnClosing(e);
    }
}
