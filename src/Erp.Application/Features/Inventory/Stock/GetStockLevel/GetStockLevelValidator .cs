using FluentValidation;

namespace Erp.Application.Features.Inventory.Stock.GetStockLevel;

public sealed class GetStockLevelValidator : AbstractValidator<GetStockLevelQuery>
{
    public GetStockLevelValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
    }
}