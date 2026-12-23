using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using Lueftungstool.Wpf.Utilities;

using Lueftungstool.Wpf.Dialogs;

namespace Lueftungstool.Wpf.Views;

public partial class DeviceEditDialog : DialogBase

{

    public DeviceEditDialog(DeviceEditViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        // Events global am Window abfangen (stabiler als Event-Wiring im DataTemplate)
        AddHandler(TextBox.PreviewTextInputEvent,
            new TextCompositionEventHandler(Field_PreviewTextInput), true);

        AddHandler(UIElement.PreviewKeyDownEvent,
            new KeyEventHandler(Field_PreviewKeyDown), true);

        DataObject.AddPastingHandler(this, Field_Pasting);
    }

    private static readonly Regex RxDigitsDec = new(@"^[0-9\.,]+$");
    private static readonly Regex RxDigitsDecMinus = new(@"^[0-9\.,-]+$");

    private static bool AllowsMinus(FeldArt art) =>
        art == FeldArt.Temperatur; // nur Temperatur darf negativ sein

    private static bool IsDecimalSeparator(string s) => s == "." || s == ",";

    // tb.Text kann bei Bindings kurzzeitig null werden -> null-safe
    private static bool TextHasSep(string? text)
        => !string.IsNullOrEmpty(text) && (text.Contains('.') || text.Contains(','));

    private static bool SelectionHasSep(TextBox tb)
    {
        var sel = tb.SelectedText ?? "";
        return sel.Contains('.') || sel.Contains(',');
    }


    private static FieldRowVM? GetRow(object sender)
    {
        if (sender is not FrameworkElement fe) return null;
        return fe.DataContext as FieldRowVM;
    }

    private void Field_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (e.OriginalSource is not TextBox tb) return;

        var row = tb.DataContext as FieldRowVM;
        if (row is null) return;

        var art = row.Art;

        // Grundzeichen prüfen
        var rx = AllowsMinus(art) ? RxDigitsDecMinus : RxDigitsDec;
        if (!rx.IsMatch(e.Text))
        {
            e.Handled = true;
            return;
        }

        // Minus nur am Anfang und nur einmal (nur Temperatur)
        if (e.Text == "-")
        {
            if (!AllowsMinus(art))
            {
                e.Handled = true;
                return;
            }

            // caret muss ganz links sein (oder alles selektiert)
            var caretOk = tb.SelectionStart == 0;
            var alreadyMinus = (tb.Text ?? "").Contains('-') && !((tb.SelectedText ?? "").Contains('-'));

            if (!caretOk || alreadyMinus)
            {
                e.Handled = true;
                return;
            }
        }

        // Dezimaltrenner nur einmal (.,)
        if (IsDecimalSeparator(e.Text))
        {
            // Wenn schon Sep vorhanden und Selection ersetzt ihn nicht -> block
            if (TextHasSep(tb.Text) && !SelectionHasSep(tb))
            {
                e.Handled = true;
                return;
            }
        }
    }

    private void Field_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is not TextBox tb) return;

        var row = tb.DataContext as FieldRowVM;
        if (row is null) return;

        // dein KeyDown-Code
    }


    private void Field_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.OriginalSource is not TextBox tb) return;

        var row = tb.DataContext as FieldRowVM;
        if (row is null) return;

        if (e.SourceDataObject is null)
        {
            e.CancelCommand();
            return;
        }

        if (!e.SourceDataObject.GetDataPresent(DataFormats.Text, true))
        {
            e.CancelCommand();
            return;
        }

        var paste = e.SourceDataObject.GetData(DataFormats.Text) as string ?? "";
        paste = paste.Trim();
        if (paste.Length == 0) return;

        var art = row.Art;

        var rx = AllowsMinus(art) ? RxDigitsDecMinus : RxDigitsDec;
        if (!rx.IsMatch(paste))
        {
            e.CancelCommand();
            return;
        }

        // Minus-Regeln (nur Temperatur)
        if (paste.Contains('-'))
        {
            if (!AllowsMinus(art))
            {
                e.CancelCommand();
                return;
            }

            // nur ein '-' und nur am Anfang
            if (paste.IndexOf('-') != 0 || paste.LastIndexOf('-') != 0)
            {
                e.CancelCommand();
                return;
            }

            // wenn Text schon '-' hat und Selection es nicht ersetzt -> block
            if ((tb.Text ?? "").Contains('-') && !((tb.SelectedText ?? "").Contains('-')))
            {
                e.CancelCommand();
                return;
            }
        }

        // Dezimaltrenner: in Paste max. 1 (und nicht beide)
        int dots = 0, commas = 0;
        foreach (var c in paste)
        {
            if (c == '.') dots++;
            else if (c == ',') commas++;
        }
        if (dots + commas > 1) { e.CancelCommand(); return; }
        if (dots == 1 && commas == 1) { e.CancelCommand(); return; }

        // wenn Text schon Sep hat und Paste bringt Sep und Selection ersetzt ihn nicht -> block
        if (TextHasSep(tb.Text) && (dots + commas == 1) && !SelectionHasSep(tb))
        {
            e.CancelCommand();
            return;
        }

    }
    private void OctaveBandBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab) return;
        if (sender is not TextBox tb) return;
        if (OctaveBandsList is null) return;

        // Optional: wenn du trotzdem "raus-tabben" willst, dann z.B. mit Ctrl+Tab erlauben:
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            return;

        // Wir übernehmen Tab immer selbst, damit der Fokus NICHT aus der Gruppe fällt
        e.Handled = true;

        // aktuellen Text sicher ins Binding schreiben
        tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();

        // Fokus-Reihenfolge: nur aktiv/sichtbar
        var boxes = FindVisualChildren<TextBox>(OctaveBandsList)
            .Where(x => x.IsEnabled && x.Visibility == Visibility.Visible && x.IsTabStop)
            .ToList();

        if (boxes.Count == 0) return;

        var idx = boxes.IndexOf(tb);
        if (idx < 0) idx = 0;

        int dir = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1;

        // Wrap-Around: niemals aus der Oktavband-Gruppe raus-tabben
        int next = (idx + dir + boxes.Count) % boxes.Count;

        boxes[next].Focus();
        boxes[next].SelectAll();
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        if (root == null) yield break;

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);

            if (child is T t)
                yield return t;

            foreach (var sub in FindVisualChildren<T>(child))
                yield return sub;
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is DeviceEditViewModel vm)
            vm.ApplyToDevice();

        DialogResult = true;
        Close();
    }
    private void OctaveBandsList_IsKeyboardFocusWithinChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // Fokus ist irgendwo innerhalb der Oktavband-Liste
        if (OctaveBandsList.IsKeyboardFocusWithin)
            SoundEditGate.Enter();
        else
            SoundEditGate.Exit();
    }

}
