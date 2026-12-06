namespace Backline.Api.Infrastructure.Auth;

// Temporary, it will be replaced in Part D when the auth service will be integrated
sealed class PlaceholderCurrentUser : ICurrentUser
{
    public string Id { get; } = "alice";
}