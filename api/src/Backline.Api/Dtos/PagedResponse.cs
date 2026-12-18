namespace Backline.Api.Dtos;

/// One page of results.
public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
