using System.Reflection;
using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.Common.Behaviours;

public class AuthorizationBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IMessage
{
    private readonly IUser _user;
    private readonly IIdentityService _identityService;
    private readonly IPermissionService _permissionService;

    public AuthorizationBehaviour(IUser user, IIdentityService identityService, IPermissionService permissionService)
    {
        _user = user;
        _identityService = identityService;
        _permissionService = permissionService;
    }

    public async ValueTask<TResponse> Handle(TRequest request, MessageHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
    {
        var authorizeAttributes = request.GetType().GetCustomAttributes<AuthorizeAttribute>().ToList();

        if (authorizeAttributes.Count == 0)
        {
            return await next(request, cancellationToken);
        }

        // Must be authenticated user
        var userId = _user.Id ?? throw new UnauthorizedAccessException();

        // Administrator là quyền cao nhất: vượt qua mọi kiểm tra role / policy / permission.
        if (await _permissionService.IsAdministratorAsync(userId, cancellationToken))
        {
            return await next(request, cancellationToken);
        }

        // Role-based: thuộc ít nhất một role được liệt kê
        var requiredRoles = authorizeAttributes
            .Where(a => !string.IsNullOrWhiteSpace(a.Roles))
            .SelectMany(a => a.Roles.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .ToList();

        if (requiredRoles.Count > 0 && !requiredRoles.Any(role => _user.Roles?.Contains(role) ?? false))
        {
            throw new ForbiddenAccessException();
        }

        // Policy-based
        foreach (var policy in authorizeAttributes.Select(a => a.Policy).Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            if (!await _identityService.AuthorizeAsync(userId, policy))
            {
                throw new ForbiddenAccessException();
            }
        }

        // Permission-based: phải có đủ tất cả permission được yêu cầu
        foreach (var permission in authorizeAttributes.Select(a => a.Permission).Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            if (!await _permissionService.HasPermissionAsync(userId, permission, cancellationToken))
            {
                throw new ForbiddenAccessException();
            }
        }

        return await next(request, cancellationToken);
    }
}
