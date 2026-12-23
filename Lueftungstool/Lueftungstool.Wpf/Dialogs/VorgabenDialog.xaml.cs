using Lueftungstool.Wpf.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// Eigene Vorgaben des Anwenders: Richtgeschwindigkeiten, Luftraten je Raumluft-Stufe,
/// Grenzwerte der Behaglichkeit, Richtwerte der Wärmerückgewinnung, Rechenwerte des
/// Leitungsnetzes und Titel der BKP-Kapitel. Gespeichert wird nur
/// mit «Speichern»; «Abbrechen» verwirft die Eingaben.
/// </summary>
public partial class VorgabenDialog : DialogBase
{
    private readonly VorgabenViewModel _vm;

    /// <summary>Die Vorgaben wurden gespeichert und in Kraft gesetzt.</summary>
    public bool Gespeichert { get; private set; }

    public VorgabenDialog(VorgabenViewModel? viewModel = null)
    {
        InitializeComponent();
        _vm = viewModel ?? new VorgabenViewModel();
        DataContext = _vm;
    }

    private void StufeHinzufuegen_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        _vm.StufeHinzufuegenCommand.Execute(null);

        // Die neue Zeile zeigen und gleich zum Tippen bereitstellen
        if (_vm.SelectedStufe is not { } neu) return;

        StufenGrid.ScrollIntoView(neu);
        StufenGrid.CurrentCell = new DataGridCellInfo(neu, StufenGrid.Columns[0]);
        StufenGrid.Focus();
        StufenGrid.BeginEdit();
    }

    private void Startwerte_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        _vm.StartwerteWiederherstellenCommand.Execute(null);
    }

    private void BkpTitelHinzufuegen_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        _vm.BkpTitelHinzufuegenCommand.Execute(null);

        if (_vm.SelectedBkpTitel is not { } neu) return;

        BkpGrid.ScrollIntoView(neu);
        BkpGrid.CurrentCell = new DataGridCellInfo(neu, BkpGrid.Columns[0]);
        BkpGrid.Focus();
        BkpGrid.BeginEdit();
    }

    private void BkpVorschlag_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        _vm.BkpVorschlagWiederherstellenCommand.Execute(null);
    }

    private void Speichern_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        try
        {
            _vm.Speichern();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this,
                $"Die Vorgaben konnten nicht gespeichert werden:\n{ex.Message}",
                "Eigene Vorgaben", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Gespeichert = true;
        Close();
    }

    private void Abbrechen_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>Übernimmt eine noch offene Zelleneingabe in die Zeile.</summary>
    private void CommitEdits()
    {
        StufenGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        StufenGrid.CommitEdit(DataGridEditingUnit.Row, true);
        BkpGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        BkpGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }
}
