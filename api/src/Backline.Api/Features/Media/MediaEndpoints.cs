using Backline.Api.Features.Artists;
using Backline.Api.Infrastructure;
using Backline.Api.Infrastructure.Auth;
using Backline.Api.Infrastructure.Database;
using Backline.Api.Infrastructure.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Backline.Api.Features.Media;

public static class MediaEndpoints
{
    private static MediaItemResponse ToResponse(MediaItem item) => new(
        Id: item.Id,
        Format: item.Format,
        Title: item.Title,
        Artist: item.Artist.Name,
        ReleaseYear: item.ReleaseYear,
        Label: item.Label,
        CatalogNumber: item.CatalogNumber,
        AcquiredOn: item.AcquiredOn,
        Notes: item.Notes,
        CreatedAt: item.CreatedAt,
        UpdatedAt: item.UpdatedAt
    );

    private static ProblemHttpResult MediaItemNotFound(Guid id) => TypedResults.Problem(
        detail: $"No media item with id '{id}'.",
        title: "Media item not found",
        statusCode: 404
    );

    private static ProblemHttpResult DuplicateProblem(MediaItemRequest request) => TypedResults.Problem(
        detail: $"You already have this {request.Format.ToString().ToLowerInvariant()}: {request.Artist} – {request.Title} ({request.ReleaseYear?.ToString() ?? "no year"}).",
        title: "Duplicate media item",
        statusCode: 409
    );

    private static ValidationProblem AcquiredOnValidationProblem() => TypedResults.ValidationProblem(
        title: "AcquiredOn invalid value",
        errors: new Dictionary<string, string[]> { ["acquiredOn"] = ["Acquired date cannot be in the future."] }
    );

    /// Maps the five /v1/media endpoints. They all need a token, and only see the caller's own items.
    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/v1/media").RequireAuthorization();

        group.MapPost("", async Task<Results<ProblemHttpResult, ValidationProblem, Created<MediaItemResponse>>> (
            ICurrentUser currentUser,
            ILogger<MediaItem> logger,
            IArtistResolver artists,
            TimeProvider timeProvider,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken,
            MediaItemRequest request
        ) =>
        {
            var timeInstant = timeProvider.GetUtcNow();
            var today = DateOnly.FromDateTime(timeInstant.UtcDateTime);
            if (request.AcquiredOn > today)
            {
                return AcquiredOnValidationProblem();
            }

            var artist = await artists.GetOrCreateAsync(request.Artist, cancellationToken);
            var mediaId = Guid.CreateVersion7();
            var newMediaItem = new MediaItem
            {
                Id = mediaId,
                OwnerId = currentUser.Id,
                Format = request.Format,
                Title = request.Title,
                Artist = artist,
                ArtistId = artist.Id,
                ReleaseYear = request.ReleaseYear,
                Label = request.Label,
                CatalogNumber = request.CatalogNumber,
                AcquiredOn = request.AcquiredOn,
                Notes = request.Notes,
                CreatedAt = timeInstant,
                UpdatedAt = timeInstant
            };

            dbContext.MediaItems.Add(newMediaItem);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return DuplicateProblem(request);
            }

            // Only a warning: a CD from 1975 is probably the year of the original album, not a mistake worth rejecting.
            var formatFirstYear = request.Format.FirstYear();
            if (formatFirstYear is not null && formatFirstYear > request.ReleaseYear)
            {
                logger.LogWarning("{Format} '{Title}' has release year {ReleaseYear}, before the format existed ({FirstYear}); saved anyway, check the year.",
                    request.Format,
                    LogSafe.Value(request.Title),
                    request.ReleaseYear,
                    formatFirstYear
                );
            }

            return TypedResults.Created($"/v1/media/{mediaId}", ToResponse(newMediaItem));
        });

        group.MapGet("", async Task<Results<ProblemHttpResult, Ok<PagedResponse<MediaItemResponse>>>> (
            ICurrentUser currentUser,
            IOptions<BacklineOptions> options,
            ILogger<MediaItem> logger,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken,
            string? format,
            string? search,
            int? pageSize,
            int page = 1
        ) =>
        {
            pageSize ??= options.Value.Paging.DefaultPageSize;
            if (pageSize > options.Value.Paging.MaxPageSize)
            {
                var maxPageSize = options.Value.Paging.MaxPageSize;
                logger.LogWarning("Requested page size {Requested} exceeds the maximum {Max}; using {Max}.", pageSize, maxPageSize, maxPageSize);
                pageSize = maxPageSize;
            }

            if (page < 1 || pageSize < 1)
            {
                return TypedResults.Problem(
                    statusCode: 400,
                    title: "Pagination Error",
                    detail: "page or pageSize cannot be less than 1"
                );
            }

            var query = dbContext.MediaItems
                .AsNoTracking()
                .Where(m => m.OwnerId == currentUser.Id);

            if (format is not null)
            {
                // TryParse also accepts any number, such as "7", so IsDefined checks that the format really exists.
                var isValid = Enum.TryParse(format, ignoreCase: true, out MediaFormat parsedFormat);
                if (!isValid || !Enum.IsDefined(parsedFormat))
                {
                    return TypedResults.Problem(
                        statusCode: 400,
                        title: "Wrong format",
                        detail: $"Format option '{format}' is invalid"
                    );
                }
                query = query.Where(m => m.Format == parsedFormat);

            }

            if (search is not null)
            {
                var normalizedSearch = SearchText.Normalize(search);
                query = query.Where(m => EF.Functions.ILike(m.Title, $"%{search}%") || EF.Functions.ILike(m.Artist.SearchName, $"%{normalizedSearch}%"));
            }

            var total = await query.CountAsync(cancellationToken);
            var mediaItems = await query.OrderBy(m => m.Artist.Name)
                .ThenBy(m => m.Title)
                .Skip((page - 1) * (int)pageSize)
                .Take((int)pageSize)
                .Include(m => m.Artist)
                .ToListAsync(cancellationToken);

            var response = new PagedResponse<MediaItemResponse>(
                [.. mediaItems.Select(ToResponse)],
                page,
                (int)pageSize,
                total
            );
            return TypedResults.Ok(response);
        });

        group.MapGet("/{id:guid}", async Task<Results<ProblemHttpResult, Ok<MediaItemResponse>>> (
            Guid id,
            ICurrentUser currentUser,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken
        ) =>
        {
            var mediaItem = await dbContext.MediaItems
                .AsNoTracking()
                .Where(m => m.Id == id && m.OwnerId == currentUser.Id)
                .Include(m => m.Artist)
                .FirstOrDefaultAsync(cancellationToken);
            if (mediaItem is null)
            {
                return MediaItemNotFound(id);
            }

            return TypedResults.Ok(ToResponse(mediaItem));
        });

        group.MapPut("/{id:guid}", async Task<Results<ProblemHttpResult, ValidationProblem, Ok<MediaItemResponse>>> (
            Guid id,
            ICurrentUser currentUser,
            IArtistResolver artistResolver,
            TimeProvider timeProvider,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken,
            MediaItemRequest request
        ) =>
        {
            var timeInstant = timeProvider.GetUtcNow();
            var today = DateOnly.FromDateTime(timeInstant.UtcDateTime);
            if (request.AcquiredOn > today)
            {
                return AcquiredOnValidationProblem();
            }

            var mediaItem = await dbContext.MediaItems
                .Where(m => m.Id == id && m.OwnerId == currentUser.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (mediaItem is null)
            {
                return MediaItemNotFound(id);
            }

            var artist = await artistResolver.GetOrCreateAsync(request.Artist, cancellationToken);
            mediaItem.Format = request.Format;
            mediaItem.Title = request.Title;
            mediaItem.Artist = artist;
            mediaItem.ArtistId = artist.Id;
            mediaItem.ReleaseYear = request.ReleaseYear;
            mediaItem.Label = request.Label;
            mediaItem.CatalogNumber = request.CatalogNumber;
            mediaItem.AcquiredOn = request.AcquiredOn;
            mediaItem.Notes = request.Notes;
            mediaItem.UpdatedAt = timeInstant;

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return DuplicateProblem(request);
            }

            return TypedResults.Ok(ToResponse(mediaItem));
        });

        group.MapDelete("/{id:guid}", async Task<Results<ProblemHttpResult, NoContent>> (
            Guid id,
            ICurrentUser currentUser,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken
        ) =>
        {
            var mediaItem = await dbContext.MediaItems
                .Where(m => m.Id == id && m.OwnerId == currentUser.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (mediaItem is null)
            {
                return MediaItemNotFound(id);
            }

            dbContext.MediaItems.Remove(mediaItem);
            await dbContext.SaveChangesAsync(cancellationToken);

            return TypedResults.NoContent();
        });

        return app;
    }
}
