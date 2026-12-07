namespace Backline.Api.Features.Media;

public enum MediaFormat { Cd, Dvd, Vinyl }

public static class MediaFormatExtensions
{
    public static int? FirstYear(this MediaFormat format) => format switch
    {
        MediaFormat.Cd => 1982,
        MediaFormat.Dvd => 1995,
        _ => null
    };
}
