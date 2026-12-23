using FluentValidation;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Validation;

public class RoomRowValidator : AbstractValidator<RoomRowViewModel>
{
    public RoomRowValidator()
    {
        RuleFor(x => x.Area_m2)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Fläche muss ≥ 0 sein.");

        RuleFor(x => x.Persons)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Personenanzahl muss ≥ 0 sein.");

        RuleFor(x => x.RoomVolume_m3)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Raumvolumen muss ≥ 0 sein.");

        RuleFor(x => x.Ach_1h)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Luftwechsel-Vorgabe muss ≥ 0 sein.");
    }
}
