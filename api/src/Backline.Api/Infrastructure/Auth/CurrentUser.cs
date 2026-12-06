namespace Backline.Api.Infrastructure.Auth;

// EX-02 §3.2 stub: the interface is given. The implementation (reading the "sub" claim) is yours.

/// Reads who is calling. Registered as a scoped service.
public interface ICurrentUser
{
    /// The "sub" claim of the authenticated user. Throws InvalidOperationException if called without one.
    string Id { get; }
}
