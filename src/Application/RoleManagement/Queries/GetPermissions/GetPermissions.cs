using AppEng.Application.Common.Security;

namespace AppEng.Application.RoleManagement.Queries.GetPermissions;

/// <summary>Danh mục permission, nhóm theo module.</summary>
[Authorize(Permission = Permissions.Roles.View)]
public record GetPermissionsQuery : IRequest<IReadOnlyList<PermissionGroupDto>>;

public class GetPermissionsQueryHandler : IRequestHandler<GetPermissionsQuery, IReadOnlyList<PermissionGroupDto>>
{
    public ValueTask<IReadOnlyList<PermissionGroupDto>> Handle(GetPermissionsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<PermissionGroupDto> groups = Permissions.All
            .GroupBy(Permissions.GroupOf)
            .Select(g => new PermissionGroupDto(g.Key, g.ToList()))
            .ToList();

        return ValueTask.FromResult(groups);
    }
}
