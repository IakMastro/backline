namespace Backline.Api.Features.Media;

public enum MediaFormat { Cd, Dvd, Vinyl }

public static class MediaFormatExtensions
{
    /// The year from which the format existed, or null when there is no useful limit.
    public static int? FirstYear(this MediaFormat format) => format switch
    {
        MediaFormat.Cd => 1982,
        MediaFormat.Dvd => 1995,
        _ => null
    };
}
