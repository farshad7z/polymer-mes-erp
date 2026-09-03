using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Licensing.ApplyLicense;

public sealed record ApplyLicenseCommand(string LicenseToken) : IRequest<Result<ApplyLicenseResponse>>;
