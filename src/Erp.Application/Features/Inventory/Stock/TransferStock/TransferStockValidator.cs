using FluentValidation;

namespace Erp.Application.Features.Inventory.Stock.TransferStock;

public sealed class TransferStockValidator : AbstractValidator<TransferStockCommand>
{
    public TransferStockValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.SourceWarehouseId).NotEmpty();
        RuleFor(x => x.DestinationWarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);

        // چرا این قانون لازم است: طبق منطق ساده — انتقال یک کالا از یک
        // انبار به همان انبار، بی‌معنا و احتمالاً یک اشتباه کاربر است.
        RuleFor(x => x)
            .Must(x => x.SourceWarehouseId != x.DestinationWarehouseId)
            .WithMessage("انبار مبدا و مقصد نمی‌توانند یکسان باشند.");
    }
}