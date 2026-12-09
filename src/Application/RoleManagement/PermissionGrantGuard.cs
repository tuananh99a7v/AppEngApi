using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;

namespace AppEng.Application.RoleManagement;

/// <summary>
/// Chống leo thang quyền: người không phải Administrator chỉ được cấp những permission mà chính họ đang có.
/// </summary>
internal static class PermissionGrantGuard
{
    public static async Task EnsureCanGrantAsync(
        IPermissionService permissionService, string userId, IEnumerable<string> permissions, CancellationToken cancellationToken)
    {
        if (await permissionService.IsAdministratorAsync(userId, cancellationToken))
        {
            return;
        }

        var own = await permissionService.GetPermissionsAsync(userId, cancellationToken);

        if (permissions.Any(p => !own.Contains(p)))
        {
            throw new ForbiddenAccessException();
        }
    }
}

internal static class RoleRules
{
    public static void ApplyTo<T>(IRuleBuilder<T, string> name) => name
        .NotEmpty()
        .MaximumLength(64)
        .Matches("^[A-Za-z][A-Za-z0-9_-]*$")
            .WithMessage("'{PropertyName}' chỉ gồm chữ, số, '_' hoặc '-', bắt đầu bằng chữ.");

    public static void ApplyToPermissions<T>(IRuleBuilder<T, IReadOnlyCollection<string>> permissions) => permissions
        .NotNull()
        .ForEach(p => p.Must(Permissions.Exists).WithMessage("Permission '{PropertyValue}' không tồn tại."));
}
