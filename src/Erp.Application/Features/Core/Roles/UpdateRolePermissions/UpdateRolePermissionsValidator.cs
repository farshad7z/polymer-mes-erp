using FluentValidation;

namespace Erp.Application.Features.Core.Roles.UpdateRolePermissions;

public sealed class UpdateRolePermissionsValidator : AbstractValidator<UpdateRolePermissionsCommand>
{
    public UpdateRolePermissionsValidator()
    {
        RuleFor(x => x.RoleId).NotEmpty();
        // چرا PermissionIds اینجا NotEmpty نیست (برخلاف RoleIds در
        // CreateUserCommand): یک نقش می‌تواند موقتاً هیچ Permission ای
        // نداشته باشد (مثلاً یک نقش تازه‌ساخته‌شده که هنوز پیکربندی نشده) —
        // این یک حالت معتبر و قابل‌قبول است، برخلاف کاربری که اصلاً هیچ
        // نقشی ندارد (که در CreateUserCommand عمداً رد شد).
    }
}