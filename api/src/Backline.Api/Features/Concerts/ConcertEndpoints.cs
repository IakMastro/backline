using Backline.Api.Features.Artists;
using Backline.Api.Features.Media;
using Backline.Api.Features.Venues;
using Backline.Api.Infrastructure;
using Backline.Api.Infrastructure.Auth;
using Backline.Api.Infrastructure.Database;
using Backline.Api.Infrastructure.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Backline.Api.Features.Concerts;

public static class ConcertEndpoints
{
    private static ConcertResponse ToResponse(Concert concert) => new(
        Id: concert.Id,
        Title: concert.Title,
        Date: concert.Date,
        Venue: new VenueRef(Id: concert.Venue.Id, Name: concert.Venue.Name, City: concert.Venue.City),
        Promoter: concert.Promoter,
        Rating: concert.Rating,
        Notes: concert.Notes,
        Artists: [.. concert.Lineup.OrderBy(l => l.BillingOrder).Select(static a => new ArtistRef(Id: a.Artist.Id, Name: a.Artist.Name))],
        CreatedAt: concert.CreatedAt,
        UpdatedAt: concert.UpdatedAt
    );

    private static ProblemHttpResult ConcertNotFound(Guid id) => TypedResults.Problem(
        detail: $"No concert with id '{id}'.",
        title: "Concert not found",
        statusCode: 404
    );

    private static ProblemHttpResult DuplicateProblem(ConcertRequest request, Venue venue) => TypedResults.Problem(
        statusCode: 409,
        title: "Duplicate concert",
        detail: $"You already have a concert at {venue.Name} on {request.Date:yyyy-MM-dd}."
    );

    /// Finds or creates the artists in normalised-name order, not in lineup order.
    /// Otherwise two requests with the same new artists in opposite order could each wait for the other (a deadlock).
    private static async Task<Dictionary<string, Artist>> ResolveArtistsAsync(
        IReadOnlyList<string> names, IArtistResolver artists, CancellationToken ct
    )
    {
        var resolved = new Dictionary<string, Artist>();
        foreach (var name in names.OrderBy(SearchText.Normalize, StringComparer.Ordinal))
        {

            resolved[name] = await artists.GetOrCreateAsync(name, ct);
        }
        return resolved;
    }

    /// Checks what the attributes on ConcertRequest can't: each name in the list, and duplicates by normalised name.
    private static ValidationProblem? ValidateLineup(IReadOnlyList<string> names)
    {
        var seen = new HashSet<string>();
        foreach (var name in names)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return TypedResults.ValidationProblem(
                    title: "Field is missing",
                    errors: new Dictionary<string, string[]> { ["artists"] = ["Artist name is missing"] }
                );
            }

            if (name.Length > 200)
            {
                return TypedResults.ValidationProblem(
                    title: "Field is too long",
                    errors: new Dictionary<string, string[]> { ["artists"] = [$"Artist '{name}' has too many characters"] }
                );
            }

            var normalizedName = SearchText.Normalize(name);
            if (!seen.Add(normalizedName))
            {
                return TypedResults.ValidationProblem(
                    title: "Duplicated lineup",
                    errors: new Dictionary<string, string[]> { ["artists"] = [$"Artist '{name}' is listed twice."] }
                );
            }
        }
        return null;
    }


    /// Maps the five /v1/concerts endpoints. They all need a token, and only see the caller's own concerts.
    public static IEndpointRouteBuilder MapConcertEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/v1/concerts").RequireAuthorization();

        group.MapPost("", async Task<Results<ProblemHttpResult, ValidationProblem, Created<ConcertResponse>>> (
            ICurrentUser currentUser,
            ILogger<Concert> logger,
            IVenueResolver venues,
            IArtistResolver artists,
            TimeProvider timeProvider,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken,
            ConcertRequest request
        ) =>
        {
            var timeInstant = timeProvider.GetUtcNow();
            var concertId = Guid.CreateVersion7();
            var newConcert = new Concert
            {
                Id = concertId,
                OwnerId = currentUser.Id,
                Title = request.Title,
                Date = request.Date,
                Promoter = request.Promoter,
                Rating = request.Rating,
                Notes = request.Notes,
                CreatedAt = timeInstant,
                UpdatedAt = timeInstant
            };

            var lineupProblems = ValidateLineup(request.Artists);
            if (lineupProblems is not null)
            {
                return lineupProblems;
            }

            // The resolvers save new venues and artists straight away. The transaction undoes that if the concert is refused.
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var venue = await venues.GetOrCreateAsync(request.Venue, request.City, cancellationToken);
            newConcert.Venue = venue;
            newConcert.VenueId = venue.Id;

            var resolved = await ResolveArtistsAsync(
                request.Artists, artists, cancellationToken
            );

            // The lineup itself keeps the order of the request.
            short billingOrder = 1;
            foreach (var name in request.Artists)
            {
                var artist = resolved[name];
                newConcert.Lineup.Add(new ConcertArtist
                {
                    ConcertId = concertId,
                    ArtistId = artist.Id,
                    Artist = artist,
                    BillingOrder = billingOrder
                });
                billingOrder += 1;
            }

            dbContext.Concerts.Add(newConcert);
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return DuplicateProblem(request, venue);
            }

            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Created($"/v1/concerts/{concertId}", ToResponse(newConcert));
        });

        group.MapGet("", async Task<Results<ProblemHttpResult, Ok<PagedResponse<ConcertResponse>>>> (
            ICurrentUser currentUser,
            IOptions<BacklineOptions> options,
            ILogger<Concert> logger,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken,
            string? search,
            string? artist,
            string? venue,
            int? year,
            int? minRating,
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

            var query = dbContext.Concerts
                .AsNoTracking()
                .Where(c => c.OwnerId == currentUser.Id);

            if (artist is not null)
            {
                query = query.Where(c => c.Lineup.Any(l => l.Artist.SearchName == SearchText.Normalize(artist)));
            }

            if (venue is not null)
            {
                query = query.Where(c => c.Venue.SearchName == SearchText.Normalize(venue));
            }

            if (year is not null)
            {
                query = query.Where(c => c.Date.Year == year);
            }

            if (minRating is not null)
            {
                query = query.Where(c => c.Rating >= minRating);
            }

            if (search is not null)
            {
                // Titles have no normalised column, so accents do matter when searching in them.
                var normalizedSearch = SearchText.Normalize(search);
                query = query.Where(c =>
                    c.Lineup.Any(l => EF.Functions.ILike(l.Artist.SearchName, $"%{normalizedSearch}%")) ||
                    EF.Functions.ILike(c.Venue.SearchName, $"%{normalizedSearch}%") ||
                    EF.Functions.ILike(c.Title, $"%{search}%")
                );
            }

            var total = await query.CountAsync(cancellationToken);
            var concerts = await query.OrderByDescending(c => c.Date)
                .ThenBy(c => c.Title)
                // Id breaks ties, so a concert can't show up on two pages or on none.
                .ThenBy(c => c.Id)
                .Skip((page - 1) * (int)pageSize)
                .Take((int)pageSize)
                .Include(c => c.Venue)
                .Include(c => c.Lineup)
                    .ThenInclude(c => c.Artist)
                .ToListAsync(cancellationToken);

            var response = new PagedResponse<ConcertResponse>(
                [.. concerts.Select(ToResponse)],
                page,
                (int)pageSize,
                total
            );
            return TypedResults.Ok(response);
        });

        group.MapGet("/{id:guid}", async Task<Results<ProblemHttpResult, Ok<ConcertResponse>>> (
            Guid id,
            ICurrentUser currentUser,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken
        ) =>
        {
            var concert = await dbContext.Concerts
                .AsNoTracking()
                .Where(c => c.Id == id && c.OwnerId == currentUser.Id)
                .Include(c => c.Venue)
                .Include(c => c.Lineup)
                    .ThenInclude(l => l.Artist)
                .FirstOrDefaultAsync(cancellationToken);
            if (concert is null)
            {
                return ConcertNotFound(id);
            }

            return TypedResults.Ok(ToResponse(concert));
        });

        group.MapPut("/{id:guid}", async Task<Results<ProblemHttpResult, ValidationProblem, Ok<ConcertResponse>>> (
            Guid id,
            ICurrentUser currentUser,
            IArtistResolver artists,
            IVenueResolver venues,
            TimeProvider timeProvider,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken,
            ConcertRequest request
        ) =>
        {
            var timeInstant = timeProvider.GetUtcNow();

            var lineupProblems = ValidateLineup(request.Artists);
            if (lineupProblems is not null)
            {
                return lineupProblems;
            }

            var concert = await dbContext.Concerts
                .Where(c => c.Id == id && c.OwnerId == currentUser.Id)
                .Include(c => c.Lineup)
                .FirstOrDefaultAsync(cancellationToken);
            if (concert is null)
            {
                return ConcertNotFound(id);
            }

            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var venue = await venues.GetOrCreateAsync(request.Venue, request.City, cancellationToken);

            var resolved = await ResolveArtistsAsync(
                request.Artists, artists, cancellationToken
            );

            short billingOrder = 1;
            List<ConcertArtist> lineup = [];
            foreach (var name in request.Artists)
            {
                var artist = resolved[name];
                lineup.Add(new ConcertArtist
                {
                    ConcertId = concert.Id,
                    ArtistId = artist.Id,
                    Artist = artist,
                    BillingOrder = billingOrder
                });
                billingOrder += 1;
            }
            // Delete the old lineup first. In a single save, the new rows could clash with the old ones,
            // which have the same keys and billing orders.
            concert.Lineup.Clear();
            await dbContext.SaveChangesAsync(cancellationToken);

            concert.Title = request.Title;
            concert.Date = request.Date;
            concert.Promoter = request.Promoter;
            concert.Rating = request.Rating;
            concert.Notes = request.Notes;
            concert.Lineup = lineup;
            concert.Venue = venue;
            concert.VenueId = venue.Id;
            concert.UpdatedAt = timeInstant;

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return DuplicateProblem(request, venue);
            }

            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(ToResponse(concert));
        });

        group.MapDelete("/{id:guid}", async Task<Results<ProblemHttpResult, NoContent>> (
            Guid id,
            ICurrentUser currentUser,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken
        ) =>
        {
            var concert = await dbContext.Concerts
                .Where(c => c.Id == id && c.OwnerId == currentUser.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (concert is null)
            {
                return ConcertNotFound(id);
            }

            dbContext.Concerts.Remove(concert);
            await dbContext.SaveChangesAsync(cancellationToken);
            return TypedResults.NoContent();
        });

        return app;
    }
}