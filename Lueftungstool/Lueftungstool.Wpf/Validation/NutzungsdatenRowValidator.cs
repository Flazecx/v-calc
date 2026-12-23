using FluentValidation;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Validation;

public class NutzungsdatenRowValidator : AbstractValidator<NutzungsdatenRowViewModel>
{
    public NutzungsdatenRowValidator()
    {
        // Nutzung nur pflicht wenn andere Felder ausgefüllt
        RuleFor(x => x.Nutzung)
            .NotEmpty()
            .When(x => x.HasAnyInput())
            .WithMessage("Nutzung fehlt.");

        RuleFor(x => x.VdotProPerson_m3h)
            .Must(BeNonNegativeNumberOrEmpty)
            .WithMessage("Wert muss ≥ 0 sein.");

        RuleFor(x => x.VdotProFlaeche_m3hm2)
            .Must(BeNonNegativeNumberOrEmpty)
            .WithMessage("Wert muss ≥ 0 sein.");

        RuleFor(x => x.TSoll_C)
            .Must(BeNumberOrEmpty)
            .WithMessage("Zahl erwartet.");

        RuleFor(x => x.RhSoll_pct)
            .Must(BeValidRhOrEmpty)
            .WithMessage("r.F. muss zwischen 0 und 100 liegen.");
    }

    private static bool BeNumberOrEmpty(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        return double.TryParse(value.Replace(',', '.'),
            System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out _);
    }

    private static bool BeNonNegativeNumberOrEmpty(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!double.TryParse(value.Replace(',', '.'),
            System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var v)) return false;
        return v >= 0;
    }

    private static bool BeValidRhOrEmpty(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!double.TryParse(value.Replace(',', '.'),
            System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var v)) return false;
        return v >= 0 && v <= 100;
    }
}
