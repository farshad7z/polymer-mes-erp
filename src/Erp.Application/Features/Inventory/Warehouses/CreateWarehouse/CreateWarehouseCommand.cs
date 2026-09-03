using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Warehouses.CreateWarehouse;

public sealed record CreateWarehouseCommand(string Name, string Code, string? Address, bool IsDefault)
    : IRequest<Result<CreateWarehouseResponse>>, ITransactionalRequest;

public sealed record CreateWarehouseResponse(Guid Id, string Name);