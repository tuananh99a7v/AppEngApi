using AppEng.Application.Common.Interfaces;

namespace AppEng.Web.Services;

/// <summary>User hiện tại, đọc từ claim của JWT ("sub", "role").</summary>
public class CurrentUser : IUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? Id => _httpContextAccessor.HttpContext?.User?.FindFirst("sub")?.Value;

    public List<string>? Roles => _httpContextAccessor.HttpContext?.User?.FindAll("role").Select(x => x.Value).ToList();
}
