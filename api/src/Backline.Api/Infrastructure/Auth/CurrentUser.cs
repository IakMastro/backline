using System.Security.Claims;

namespace Backline.Api.Infrastructure.Auth;

/// Reads who is calling. Registered as a scoped service.
public interface ICurrentUser
{
    /// The "sub" claim of the authenticated user. Throws InvalidOperationException if called without one.
    string Id { get; }
}

sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public string Id => httpContextAccessor.HttpContext?.User.FindFirstValue("sub") ?? throw new InvalidOperationException("No authenticated user with a 'sub' claim.");
}
