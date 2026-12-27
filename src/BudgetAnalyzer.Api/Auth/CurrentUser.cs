using System.Security.Claims;
using BudgetAnalyzer.Application.Abstractions;

namespace BudgetAnalyzer.Api.Auth;

public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;
    private Guid? _userId;

    public CurrentUser(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    public Guid UserId => _userId ??= ReadUserId();

    private Guid ReadUserId()
    {
        var value = _accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("No authenticated user in context.");
        return Guid.Parse(value);
    }
}
