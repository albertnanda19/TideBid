using FluentValidation;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Application.CorrectLanding;

public sealed class CorrectLandingValidator : AbstractValidator<CorrectLandingCommand>
{
    private readonly TimeProvider _timeProvider;

    public CorrectLandingValidator(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
        RuleFor(command => command.LandingId)
            .Must(id => id != Guid.Empty)
            .WithErrorCode(LandingErrorCodes.IdRequired)
            .WithMessage("Landing id is required.");
        RuleFor(command => command).Custom((command, context) =>
        {
            var failures = LandingDeclarationValidation.Validate(
                command.VesselName,
                command.VesselRegistrationNumber,
                command.SkipperName,
                command.CatchZoneCode,
                command.LandedAt,
                _timeProvider.GetUtcNow(),
                command.CorrectedBy,
                LandingErrorCodes.CorrectedByRequired,
                "Corrector identity is required.",
                "CorrectedBy");
            foreach (var failure in failures)
            {
                context.AddFailure(failure);
            }
        });
    }
}
