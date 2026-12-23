using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Lueftungstool.Core.Parsing;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Zahlenfelder nehmen Komma und Punkt gleichermassen als Dezimaltrennzeichen.
/// <para>
/// Ein Eingabefeld, das direkt an eine Kommazahl gebunden ist, liest seinen Text in der Sprache
/// des Feldes. Ohne Zutun wird dabei das jeweils andere Zeichen als Tausendertrennung
/// verstanden und stillschweigend verschluckt: «0,25» wird zu 25, in einem deutsch
/// eingestellten Feld «15.1» zu 151. Diese Klasse verhindert das an einer Stelle für alle
/// Felder – heutige und künftige:
/// </para>
/// <list type="bullet">
/// <item>Beim Tippen wird Komma bzw. Punkt als das Dezimaltrennzeichen des Feldes eingesetzt.</item>
/// <item>Beim Einfügen aus der Zwischenablage ebenso.</item>
/// <item>Beim Verlassen des Feldes wird ein Text, den das Feld nicht eindeutig lesen kann
/// («1'200», «3000 m3/h»), in eine eindeutige Zahl umgeschrieben. Was keine Zahl ist, bleibt
/// stehen und wird vom Feld als Fehler markiert.</item>
/// <item>Die Eingabetaste übernimmt den Wert eines einzeiligen Feldes wie das Verlassen des
/// Feldes. Sonst bliebe der alte Wert stehen, bis der Fokus wandert – auch dann, wenn die
/// Eingabetaste gleichzeitig die Standard-Schaltfläche eines Dialogs auslöst.</item>
/// <item>Felder ohne Zahlenformat, die bei jedem Tastendruck rechnen, behalten den getippten
/// Text. (Mit Zahlenformat schreibt das Feld nach jedem Zeichen den formatierten Wert zurück
/// und verschluckt den Dezimalpunkt – solche Felder dürfen den Wert erst beim Verlassen
/// übernehmen; ein Test wacht darüber.)</item>
/// </list>
/// <para>
/// Betroffen sind nur Felder, die ohne eigenen Umwandler an eine Kommazahl gebunden sind.
/// Textfelder und Felder mit ganzen Zahlen bleiben, wie sie sind.
/// </para>
/// </summary>
public static class ZahlenEingabe
{
    private static bool _registriert;
    private static readonly ConcurrentDictionary<(Type, string), bool> _istKommazahl = new();

    /// <summary>
    /// <c>false</c>, wenn die Einstellung «getippter Text bleibt stehen» nicht mehr gesetzt
    /// werden konnte (zu spät aufgerufen).
    /// </summary>
    public static bool TextBleibtBeimTippen { get; private set; } = true;


    /// <summary>Einmal beim Programmstart aufrufen, bevor das erste Fenster entsteht.</summary>
    public static void Registrieren()
    {
        if (_registriert) return;
        _registriert = true;

        // Den getippten Text nicht nach jedem Zeichen durch den gelesenen Wert ersetzen.
        // Meldet das Rechenmodell selbst einen anderen Wert (z. B. begrenzt), zeigt das Feld
        // ihn weiterhin an. Die Einstellung lässt sich nur setzen, bevor das erste Feld sie
        // gelesen hat – darum ganz am Anfang des Programmstarts aufrufen.
        try
        {
            FrameworkCompatibilityPreferences.KeepTextBoxDisplaySynchronizedWithTextProperty = false;
        }
        catch (InvalidOperationException)
        {
            TextBleibtBeimTippen = false;
        }

        EventManager.RegisterClassHandler(typeof(TextBox), UIElement.PreviewTextInputEvent,
            new TextCompositionEventHandler(BeimTippen));
        EventManager.RegisterClassHandler(typeof(TextBox), DataObject.PastingEvent,
            new DataObjectPastingEventHandler(BeimEinfuegen));
        // Klassen-Hörer laufen vor dem Hörer der Bindung: Der Text ist bereinigt, bevor er
        // in den Wert umgewandelt wird.
        EventManager.RegisterClassHandler(typeof(TextBox), UIElement.LostFocusEvent,
            new RoutedEventHandler(BeimVerlassen));
        EventManager.RegisterClassHandler(typeof(TextBox), UIElement.PreviewKeyDownEvent,
            new KeyEventHandler(BeiTaste));
    }

    // ── Reine Regeln (ohne Oberfläche prüfbar) ─────────────────────────────

    /// <summary>Kommazahl-Typen; ganze Zahlen gehören nicht dazu.</summary>
    public static bool IstKommazahl(Type? typ)
    {
        if (typ == null) return false;
        typ = Nullable.GetUnderlyingType(typ) ?? typ;
        return typ == typeof(double) || typ == typeof(float) || typ == typeof(decimal);
    }

    /// <summary>
    /// Das Zeichen, das für ein getipptes Komma oder einen getippten Punkt einzusetzen ist;
    /// <c>null</c>, wenn nichts zu ersetzen ist.
    /// </summary>
    public static string? ErsatzFuerGetipptes(string getippt, CultureInfo kultur)
    {
        if (getippt is not ("," or ".")) return null;
        var trenner = kultur.NumberFormat.NumberDecimalSeparator;
        return getippt == trenner ? null : trenner;
    }

    /// <summary>
    /// Eingefügten Text anpassen: Enthält er genau ein Komma oder genau einen Punkt (und nicht
    /// beides), ist das ein Dezimaltrennzeichen. Alles andere bleibt unverändert.
    /// </summary>
    public static string EingefuegtesAnpassen(string text, CultureInfo kultur)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var kommas = text.Count(c => c == ',');
        var punkte = text.Count(c => c == '.');
        if (kommas + punkte != 1) return text;

        var trenner = kultur.NumberFormat.NumberDecimalSeparator;
        return text.Replace(",", trenner).Replace(".", trenner);
    }

    /// <summary>
    /// Text eines Zahlenfeldes beim Verlassen: der Text, der im Feld stehen soll, damit es ihn
    /// eindeutig liest; <c>null</c>, wenn nichts zu ändern ist (bereits eindeutig, leer oder
    /// keine Zahl).
    /// </summary>
    public static string? Bereinigt(string? text, CultureInfo kultur)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        // Schon eindeutig in der Sprache des Feldes (ohne Tausendertrennung)?
        if (double.TryParse(text, NumberStyles.Float, kultur, out _)) return null;

        var wert = Parse.DoubleOrNull(text);
        if (wert is null) return null;      // keine Zahl: stehen lassen, das Feld meldet den Fehler

        var neu = wert.Value.ToString(kultur);
        return neu == text ? null : neu;
    }

    // ── Anbindung an die Eingabefelder ────────────────────────────────

    private static void BeimTippen(object sender, TextCompositionEventArgs e)
    {
        if (e.Text is not ("," or ".")) return;
        if (sender is not TextBox feld || feld.IsReadOnly) return;
        if (!IstZahlenfeld(feld, out var kultur)) return;

        var ersatz = ErsatzFuerGetipptes(e.Text, kultur);
        if (ersatz == null) return;

        var start = feld.SelectionStart;
        feld.SelectedText = ersatz;
        feld.SelectionLength = 0;
        feld.CaretIndex = start + ersatz.Length;
        e.Handled = true;
    }

    private static void BeimEinfuegen(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox feld || feld.IsReadOnly) return;
        if (!e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText, true)) return;
        if (e.SourceDataObject.GetData(DataFormats.UnicodeText, true) is not string text) return;
        if (!IstZahlenfeld(feld, out var kultur)) return;

        var neu = EingefuegtesAnpassen(text, kultur);
        if (neu == text) return;

        var daten = new DataObject();
        daten.SetData(DataFormats.UnicodeText, neu);
        e.DataObject = daten;
    }

    private static void BeimVerlassen(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox feld || feld.IsReadOnly) return;
        if (!IstZahlenfeld(feld, out var kultur)) return;

        // Nur anfassen, was der Anwender geändert hat. Ein unberührtes Feld zeigt den Wert
        // oft gerundet an – der angezeigte Text darf nie zum Wert werden.
        if (BindingOperations.GetBindingExpression(feld, TextBox.TextProperty) is not { IsDirty: true }) return;

        var neu = Bereinigt(feld.Text, kultur);
        if (neu != null) feld.Text = neu;
    }

    /// <summary>
    /// Eingabetaste in einem einzeiligen Feld, das seinen Wert erst beim Verlassen übernimmt:
    /// jetzt übernehmen. Die Taste wird nicht verbraucht – was sie sonst auslöst (nächste
    /// Zeile, Standard-Schaltfläche), geschieht danach mit dem neuen Wert.
    /// </summary>
    private static void BeiTaste(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (sender is not TextBox feld || feld.IsReadOnly || feld.AcceptsReturn) return;

        var ausdruck = BindingOperations.GetBindingExpression(feld, TextBox.TextProperty);
        var bindung = ausdruck?.ParentBinding;
        if (ausdruck == null || bindung == null) return;
        if (bindung.Mode is BindingMode.OneWay or BindingMode.OneTime) return;
        if (bindung.UpdateSourceTrigger is not (UpdateSourceTrigger.LostFocus or UpdateSourceTrigger.Default))
            return;

        // Nur übernehmen, was der Anwender geändert hat (siehe BeimVerlassen).
        if (!ausdruck.IsDirty) return;

        if (IstZahlenfeld(feld, out var kultur))
        {
            var neu = Bereinigt(feld.Text, kultur);
            if (neu != null) feld.Text = neu;
        }

        ausdruck.UpdateSource();
    }

    /// <summary>
    /// Ein Feld, das ohne eigenen Umwandler schreibend an eine Kommazahl gebunden ist.
    /// </summary>
    public static bool IstZahlenfeld(TextBox feld, out CultureInfo kultur)
    {
        kultur = CultureInfo.InvariantCulture;

        var ausdruck = BindingOperations.GetBindingExpression(feld, TextBox.TextProperty);
        var bindung = ausdruck?.ParentBinding;
        if (ausdruck == null || bindung == null) return false;
        if (bindung.Converter != null) return false;
        if (bindung.Mode is BindingMode.OneWay or BindingMode.OneTime) return false;

        var quelle = ausdruck.ResolvedSource;
        var name = ausdruck.ResolvedSourcePropertyName;
        if (quelle == null || string.IsNullOrEmpty(name)) return false;

        var typ = quelle.GetType();
        if (!_istKommazahl.GetOrAdd((typ, name), k => IstKommazahl(k.Item1.GetProperty(k.Item2)?.PropertyType)))
            return false;

        try
        {
            kultur = bindung.ConverterCulture ?? feld.Language.GetSpecificCulture();
        }
        catch (Exception)
        {
            return false;       // Sprache ohne zugehörige Kultur: Feld unverändert lassen
        }
        return true;
    }
}
