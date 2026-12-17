namespace Backline.Api.Infrastructure.Text;

public static class LogSafe
{
    public static string? Value(string? value) => value?.Replace('\n', ' ').Replace('\r', ' ');
}