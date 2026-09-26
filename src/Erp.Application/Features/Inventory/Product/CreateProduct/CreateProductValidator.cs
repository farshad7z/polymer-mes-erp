using FluentValidation;

namespace Erp.Application.Features.Inventory.Products.CreateProduct;

public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.BaseUnitOfMeasureId).NotEmpty();
        RuleFor(x => x.CostPriceAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.MinimumStockLevel).GreaterThanOrEqualTo(0);
    }
}