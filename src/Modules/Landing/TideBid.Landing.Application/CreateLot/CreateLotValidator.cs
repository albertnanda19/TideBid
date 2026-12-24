using FluentValidation;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;

namespace TideBid.Landing.Application.CreateLot;

public sealed class CreateLotValidator : AbstractValidator<CreateLotCommand>
{
    public CreateLotValidator()
    {
        RuleFor(command => command).Custom((command, context) =>
        {
            foreach (var failure in LotValidation.Validate(command))
            {
                context.AddFailure(failure);
            }
        });
    }
}
