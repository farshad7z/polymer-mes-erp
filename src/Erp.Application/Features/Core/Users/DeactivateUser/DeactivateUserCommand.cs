using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Users.DeactivateUser
{
    public sealed record DeactivateUserCommand(Guid UserId) : IRequest<Result>;

}
