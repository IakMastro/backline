using Backline.Api.Features.Media;
using Backline.Api.Infrastructure;
using Backline.Api.Infrastructure.Auth;
using Backline.Api.Infrastructure.Database;
using Backline.Api.Infrastructure.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Backline.Api.Features.Venues;

public static class VenueEndpoints
{
    public static IEndpointRouteBuilder MapVenueEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/v1/venues").RequireAuthorization();

        group.MapGet("", async Task<Results<ProblemHttpResult, Ok<PagedResponse<VenueSummary>>>> (
            ICurrentUser currentUser,
            IOptions<BacklineOptions> options,
            ILogger<Venue> logger,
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

            var query = dbContext.Venues.Where(v => v.OwnerId == currentUser.Id);

            if (search is not null)
            {
                var normalizedSearch = SearchText.Normalize(search);
                query = query.Where(v => EF.Functions.ILike(v.SearchName, $"%{normalizedSearch}%"));
            }

            var total = await query.CountAsync(cancellationToken);
            var venues = await query.OrderByDescending(v => v.Concerts.Count)
                .ThenBy(v => v.SearchName)
                .Skip((page - 1) * (int)pageSize)
                .Take((int)pageSize)
                .Select(v => new VenueSummary(v.Id, v.Name, v.City, v.Concerts.Count))
                .ToListAsync(cancellationToken);

            var response = new PagedResponse<VenueSummary>(
                venues,
                page,
                (int)pageSize,
                total
            );
            return TypedResults.Ok(response);
        });

        return app;
    }
}