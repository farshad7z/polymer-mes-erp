using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Licensing.GetLicenseHistory;

public sealed record GetLicenseHistoryQuery : IRequest<Result<List<LicenseHistoryItemDto>>>;

public sealed record LicenseHistoryItemDto(
    DateTime AppliedAt, string Status, string? PlanName, string? RejectionReason);