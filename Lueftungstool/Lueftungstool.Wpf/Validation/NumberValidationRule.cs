using System;
using System.Globalization;
using System.Windows.Controls;

namespace Lueftungstool.Wpf.Validation;

/// <summary>
/// Deklarative XAML-Validierungsregel für numerische Eingaben. Prüft Zahlenformat
/// und optionalen Wertebereich; die Fehleranzeige (rote Umrandung + Meldung) liefert
/// das globale <c>ValidationErrorTemplate</c> bzw. der <c>Validation.HasError</c>-Trigger
/// im TextBox-Style (App.xaml). Parst in der Binding-Kultur und tolerant (Komma/Punkt).
/// </summary>
public class NumberValidationRule : ValidationRule
{
    public double Min { get; set; } = double.NegativeInfinity;
    public double Max { get; set; } = double.PositiveInfinity;

    /// <summary>Leere Eingabe zulassen (sonst „Eingabe erforderlich").</summary>
    public bool AllowEmpty { get; set; }

    /// <summary>Nur ganze Zahlen zulassen.</summary>
    public bool IntegerOnly { get; set; }

    /// <summary>Feldname für die Fehlermeldung (z. B. „t_Luft").</summary>
    public string FieldName { get; set; } = "Wert";

    public override ValidationResult Validate(object value, CultureInfo cultureInfo)
    {
        var text = (value as string ?? value?.ToString() ?? string.Empty).Trim();

        if (text.Length == 0)
            return AllowEmpty
                ? ValidationResult.ValidResult
                : new ValidationResult(false, $"{FieldName}: Eingabe erforderlich.");

        if (!TryParse(text, cultureInfo, out var number))
            return new ValidationResult(false,
                IntegerOnly ? $"{FieldName}: ganze Zahl erwartet." : $"{FieldName}: Zahl erwartet.");

        if (IntegerOnly && number != Math.Floor(number))
            return new ValidationResult(false, $"{FieldName}: ganze Zahl erwartet.");

        if (number < Min || number > Max)
            return new ValidationResult(false, RangeMessage());

        return ValidationResult.ValidResult;
    }

    private static bool TryParse(string text, CultureInfo culture, out double number)
        // Bewusst in der Binding-Kultur parsen (deckt sich mit der WPF-Konvertierung,
        // im de-DE-Kontext also Komma als Dezimaltrennzeichen) — keine eigene Toleranz,
        // damit „gültig laut Rule" und „Binding aktualisiert" nie auseinanderlaufen.
        => double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, culture, out number);

    private string RangeMessage()
    {
        var hasMin = !double.IsNegativeInfinity(Min);
        var hasMax = !double.IsPositiveInfinity(Max);
        if (hasMin && hasMax) return $"{FieldName}: Wert zwischen {Min:0.###} und {Max:0.###}.";
        if (hasMin) return $"{FieldName}: mindestens {Min:0.###}.";
        if (hasMax) return $"{FieldName}: höchstens {Max:0.###}.";
        return $"{FieldName}: ungültiger Wert.";
    }
}
