namespace Backline.Api.Infrastructure.Text;

/// Makes user text safe to log. A line break in a title or name could otherwise
/// start a new line that looks like a real log entry (log forging).
/// Use it for stored values too: a user typed them first.
public static class LogSafe
{
    public static string? Value(string? value) => value?.Replace('\n', ' ').Replace('\r', ' ');
}