namespace AppEng.Application.UserManagement;

public record UserDto(string Id, string? Email, string? UserName, IReadOnlyList<string> Roles, bool IsLockedOut);

public record CurrentUserDto(
    string Id,
    string? Email,
    string? UserName,
    IReadOnlyList<string> Roles,
    IReadOnlyCollection<string> Permissions,
    bool IsAdministrator);
