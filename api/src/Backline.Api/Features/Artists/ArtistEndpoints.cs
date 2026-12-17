using Backline.Api.Features.Media;
using Backline.Api.Infrastructure;
using Backline.Api.Infrastructure.Auth;
using Backline.Api.Infrastructure.Database;
using Backline.Api.Infrastructure.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Backline.Api.Features.Artists;

public static class ArtistEndpoints
{
    public static IEndpointRouteBuilder MapArtistEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/v1/artists").RequireAuthorization();

        group.MapGet("", async Task<Results<ProblemHttpResult, Ok<PagedResponse<ArtistSummary>>>> (
            ICurrentUser currentUser,
            IOptions<BacklineOptions> options,
            ILogger<Artist> logger,
            BacklineDbContext dbContext,
            CancellationToken cancellationToken,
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

            var query = dbContext.Artists.Where(a => a.OwnerId == currentUser.Id);

            if (search is not null)
            {
                var normalizedSearch = SearchText.Normalize(search);
                query = query.Where(a => EF.Functions.ILike(a.SearchName, $"%{normalizedSearch}%"));
            }

            var total = await query.CountAsync(cancellationToken);
            // Select lets Postgres do the counting, so no concerts or media items are loaded.
            var artists = await query.OrderByDescending(a => a.Concerts.Count)
                .ThenBy(a => a.SearchName)
                .Skip((page - 1) * (int)pageSize)
                .Take((int)pageSize)
                .Select(a => new ArtistSummary(a.Id, a.Name, a.Concerts.Count, a.MediaItems.Count))
                .ToListAsync(cancellationToken);

            var response = new PagedResponse<ArtistSummary>(
                artists,
                page,
                (int)pageSize,
                total
            );
            return TypedResults.Ok(response);
        });

        return app;
    }
}