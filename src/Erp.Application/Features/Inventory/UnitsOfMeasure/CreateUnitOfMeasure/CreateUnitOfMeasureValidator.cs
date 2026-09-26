using FluentValidation;

namespace Erp.Application.Features.Inventory.UnitsOfMeasure.CreateUnitOfMeasure;

public sealed class CreateUnitOfMeasureValidator : AbstractValidator<CreateUnitOfMeasureCommand>
{
    public CreateUnitOfMeasureValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Symbol).NotEmpty().MaximumLength(10);
        RuleFor(x => x.UnitType).IsInEnum();
    }
}