using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using IxMilia.Dxf;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.Utilities;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// Fast bildschirmfüllendes Bearbeiten-Popup für eine Schema-Vorlage: Name plus
/// Symbol-Liste (Symbol / Bezeichnung / Regelung). Anlagenart, WRG und
/// Temperatur-Parameter werden bewusst in der Schema-Hauptansicht eingestellt.
/// Arbeitet auf einem Klon; der Aufrufer persistiert über das SchemaViewModel.
/// </summary>
public partial class SchemaTemplateDialog : DialogBase
{
    /// <summary>Editierbare Zeile — schreibt direkt in den geklonten DeviceDto.</summary>
    public sealed class DeviceRow : ObservableObject
    {
        public DeviceDto Dto { get; }
        public DeviceRow(DeviceDto dto) => Dto = dto;

        /// <summary>Häkchen im Auswahl-Modus (Raumbuch-Muster).</summary>
        private bool _isChecked;
        public bool IsChecked
        {
            get => _isChecked;
            set { _isChecked = value; OnPropertyChanged(); }
        }

        /// <summary>Interner Apparat-Typ (steuert Standardsymbol und Berechnung).</summary>
        public ApparatTyp Typ => Dto.Typ;

        /// <summary>
        /// Anzeigename der Zeile. Vordefinierte Katalog-Bezeichnungen setzen den
        /// internen Typ mit; eigene Bezeichnungen laufen als generisches Gerät.
        /// </summary>
        public string Bezeichnung
        {
            get => string.IsNullOrWhiteSpace(Dto.Name) ? ApparatUtilities.GetLabel(Dto.Typ) : Dto.Name;
            set
            {
                Dto.Name = value?.Trim() ?? "";
                Dto.Typ = SymbolBezeichnungKatalog.TypFor(Dto.Name);
                Dto.RegelTyp = RegelTypDefaults.For(Dto.Typ) ?? "";
                OnPropertyChanged();
                OnPropertyChanged(nameof(Typ));
                OnPropertyChanged(nameof(RegelTyp));
                OnPropertyChanged(nameof(ShowSymbol));
                OnPropertyChanged(nameof(ShowPlus));
            }
        }

        public string RegelTyp
        {
            get => Dto.RegelTyp ?? "";
            set { Dto.RegelTyp = value; OnPropertyChanged(); }
        }

        /// <summary>Symbol-Zuweisung; "" = Standardsymbol (im DTO als null geführt).</summary>
        public string CustomSymbolId
        {
            get => Dto.CustomSymbolId ?? "";
            set
            {
                Dto.CustomSymbolId = string.IsNullOrEmpty(value) ? null : value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowSymbol));
                OnPropertyChanged(nameof(ShowPlus));
            }
        }

        /// <summary>Plus in der Kachel: generisches Gerät ohne zugewiesenes Symbol.</summary>
        public bool ShowPlus => string.IsNullOrEmpty(Dto.CustomSymbolId) && Dto.Typ == ApparatTyp.Geraet;

        public bool ShowSymbol => !ShowPlus;
    }

    private readonly SchemaTemplateDto _clone;

    // ── Bindings (DataContext = this) ──
    public string TemplateName { get; set; }
    public bool CanEditName { get; }
    public ObservableCollection<DeviceRow> Rows { get; } = new();
    public System.Collections.Generic.IReadOnlyList<string> BezeichnungNamen => SymbolBezeichnungKatalog.Namen;
    public DeviceRow? SelectedRow { get; set; }
    public Visibility DeleteVisibility { get; }
    public Visibility SaveVisibility { get; }

    // ── Ergebnis für den Aufrufer ──
    public SchemaTemplateDto? ResultTemplate { get; private set; }
    public bool DeleteRequested { get; private set; }
    public bool ApplyRequested { get; private set; }
    public bool SymbolsChanged { get; private set; }

    public SchemaTemplateDialog(SchemaTemplateDto template)
    {
        // Auf einem Klon arbeiten — Abbrechen lässt das Original unberührt.
        _clone = Clone(template);

        TemplateName = _clone.Name;
        CanEditName = !_clone.IsBuiltIn;
        DeleteVisibility = _clone.IsBuiltIn ? Visibility.Collapsed : Visibility.Visible;
        SaveVisibility = _clone.IsBuiltIn ? Visibility.Collapsed : Visibility.Visible;

        foreach (var d in _clone.Devices)
            AttachRow(new DeviceRow(d), insertAt: -1);

        InitializeComponent();
        DataContext = this;

        Title = _clone.IsBuiltIn ? $"Schema-Vorlage „{_clone.Name}“ (Standard)" : $"Schema-Vorlage „{_clone.Name}“";

        // Fast bildschirmfüllend, aber nie größer als die Arbeitsfläche.
        var wa = SystemParameters.WorkArea;
        Width = Math.Min(wa.Width - 40, Math.Max(MinWidth, wa.Width * 0.9));
        Height = Math.Min(wa.Height - 40, Math.Max(MinHeight, wa.Height * 0.85));
    }

    private static SchemaTemplateDto Clone(SchemaTemplateDto src)
    {
        var json = JsonSerializer.Serialize(src);
        return JsonSerializer.Deserialize<SchemaTemplateDto>(json) ?? new SchemaTemplateDto();
    }

    /// <summary>Bindings/Liste in den Klon zurückschreiben und als Ergebnis setzen.
    /// Anlagenart/WRG/Frostschutz bleiben unverändert erhalten (Hauptansicht).</summary>
    private void CommitToResult()
    {
        _clone.Name = string.IsNullOrWhiteSpace(TemplateName) ? _clone.Name : TemplateName.Trim();
        _clone.Devices = Rows.Select(r => r.Dto).ToList();
        ResultTemplate = _clone;
    }

    // ── Zeilen ──

    private void AttachRow(DeviceRow row, int insertAt)
    {
        row.PropertyChanged += Row_PropertyChanged;
        if (insertAt < 0 || insertAt >= Rows.Count) Rows.Add(row);
        else Rows.Insert(insertAt, row);
    }

    private void Row_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeviceRow.IsChecked))
            RefreshSelectionUi();
    }

    private void AddRow_Click(object sender, RoutedEventArgs e)
    {
        var dto = new DeviceDto
        {
            Medium = Medium.Zuluft,
            Typ = ApparatTyp.Ventilator,
            Name = "Ventilator",
            RegelTyp = RegelTypDefaults.For(ApparatTyp.Ventilator) ?? "",
        };

        var idx = SelectedRow is { } sel ? Rows.IndexOf(sel) + 1 : -1;
        AttachRow(new DeviceRow(dto), idx);
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRow is not { } sel) return;
        var idx = Rows.IndexOf(sel);
        if (idx > 0) Rows.Move(idx, idx - 1);
    }

    private void MoveDown_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRow is not { } sel) return;
        var idx = Rows.IndexOf(sel);
        if (idx >= 0 && idx < Rows.Count - 1) Rows.Move(idx, idx + 1);
    }

    // ── Auswahl-Modus (Dots wie im Raumbuch) ──

    private void EnterSelect_Click(object sender, RoutedEventArgs e)
    {
        DotColumn.Visibility = Visibility.Visible;
        SelectModeButton.Visibility = Visibility.Collapsed;
        SelectActions.Visibility = Visibility.Visible;
        RefreshSelectionUi();
    }

    private void ExitSelect_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in Rows)
            r.IsChecked = false;
        DotColumn.Visibility = Visibility.Collapsed;
        SelectActions.Visibility = Visibility.Collapsed;
        SelectModeButton.Visibility = Visibility.Visible;
    }

    private void RefreshSelectionUi()
    {
        var n = Rows.Count(r => r.IsChecked);
        CheckedCountText.Text = $"{n} ausgewählt";
        DeleteCheckedButton.IsEnabled = n > 0;
    }

    private void DeleteChecked_Click(object sender, RoutedEventArgs e)
    {
        var targets = Rows.Where(r => r.IsChecked).ToList();
        if (targets.Count == 0) return;

        if (targets.Count >= 2 &&
            !StyledMessageDialog.ShowConfirmation($"{targets.Count} Zeilen wirklich löschen?", "Löschen", this))
            return;

        foreach (var r in targets)
        {
            r.PropertyChanged -= Row_PropertyChanged;
            Rows.Remove(r);
        }
        RefreshSelectionUi();
    }

    // ── Symbol-Kachel: Klick wählt eine DXF vom PC, Rechtsklick = Standardsymbol ──

    private void SymbolTile_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not DeviceRow row) return;
        e.Handled = true;
        PickSymbolFromPc(row);
    }

    private void SymbolTile_MouseRightButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not DeviceRow row) return;
        e.Handled = true;
        row.CustomSymbolId = ""; // zurück zum Standardsymbol nach Typ
    }

    /// <summary>
    /// DXF vom PC wählen, alle verwertbaren Block-Definitionen in die Bibliothek
    /// übernehmen und das erste Symbol dieser Zeile zuweisen.
    /// </summary>
    private void PickSymbolFromPc(DeviceRow row)
    {
        var ofd = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "DXF-Dateien (*.dxf)|*.dxf|Alle Dateien (*.*)|*.*",
            Title = "Symbol wählen (DXF)",
        };
        if (ofd.ShowDialog() != true) return;

        try
        {
            DxfFile file;
            using (var fs = File.OpenRead(ofd.FileName))
                file = DxfFile.Load(fs);

            var lib = SchemaSymbolStore.LoadAll();
            int uebernommen = 0;
            SchemaSymbolDto? erstes = null;

            foreach (var block in file.Blocks)
            {
                // Anonyme Blöcke (*Model_Space …) und leere Definitionen überspringen.
                if (string.IsNullOrWhiteSpace(block.Name) || block.Name.StartsWith("*")) continue;
                if (block.Entities.Count == 0) continue;

                var data = DxfSymbolConverter.Convert(block);
                if (data.Lines.Count == 0 && data.Arcs.Count == 0 && data.Polylines.Count == 0) continue;

                // Voller Blockname ist der eindeutige Schlüssel (Klarnamen wiederholen sich).
                var existing = lib.FirstOrDefault(s => s.BlockName == block.Name);
                if (existing is not null)
                {
                    existing.Symbol = data;
                    erstes ??= existing;
                }
                else
                {
                    var neu = new SchemaSymbolDto
                    {
                        Name = DisplayNameFromBlock(block.Name),
                        BlockName = block.Name,
                        Symbol = data,
                    };
                    lib.Add(neu);
                    erstes ??= neu;
                }
                uebernommen++;
            }

            if (erstes is null)
            {
                MessageBox.Show(
                    "Keine verwertbaren Block-Definitionen gefunden. Bitte den DXF-Export prüfen (Symbole müssen als benannte Blöcke vorliegen).",
                    "Symbol wählen", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SchemaSymbolStore.SaveAll(lib);
            SchemaSymbolLibrary.Invalidate();
            SymbolsChanged = true;

            row.CustomSymbolId = erstes.Id;

            if (uebernommen > 1)
                MessageBox.Show(
                    $"{uebernommen} Symbole in die Bibliothek übernommen — „{erstes.Name}“ wurde dieser Zeile zugewiesen.",
                    "Symbol wählen", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Symbol konnte nicht geladen werden: {ex.Message}",
                "Symbol wählen", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Lesbarer Anzeigename = Klarnamen-Teil vor dem ID-Suffix (z. B. „Radialventilator-A087…" → „Radialventilator").</summary>
    private static string DisplayNameFromBlock(string blockName)
    {
        var i = blockName.IndexOf('-');
        return i > 0 ? blockName[..i] : blockName;
    }

    // ── Footer ──

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (!StyledMessageDialog.ShowConfirmation(
                $"Vorlage „{_clone.Name}“ wirklich löschen?", "Vorlage löschen", this))
            return;

        DeleteRequested = true;
        CommitToResult();
        DialogResult = true;
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        ApplyRequested = true;
        CommitToResult();
        DialogResult = true;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        CommitToResult();
        DialogResult = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
