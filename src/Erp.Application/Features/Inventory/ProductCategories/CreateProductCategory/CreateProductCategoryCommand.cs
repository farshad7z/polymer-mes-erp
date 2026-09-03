using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.ProductCategories.CreateProductCategory;

public sealed record CreateProductCategoryCommand(string Name, Guid? ParentCategoryId)
    : IRequest<Result<CreateProductCategoryResponse>>, ITransactionalRequest;

public sealed record CreateProductCategoryResponse(Guid Id, string Name);