using FluentValidation;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Domain.Landings;

namespace TideBid.Landing.Application.RecordLanding;

public sealed class RecordLandingValidator : AbstractValidator<RecordLandingCommand>
{
    private readonly TimeProvider _timeProvider;

    public RecordLandingValidator(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
        RuleFor(command => command).Custom((command, context) =>
        {
            var failures = LandingDeclarationValidation.Validate(
                command.VesselName,
                command.VesselRegistrationNumber,
                command.SkipperName,
                command.CatchZoneCode,
                command.LandedAt,
                _timeProvider.GetUtcNow(),
                command.RecordedBy,
                LandingErrorCodes.RecordedByRequired,
                "Recorder identity is required.",
                "RecordedBy");
            foreach (var failure in failures)
            {
                context.AddFailure(failure);
            }
        });
    }
}
