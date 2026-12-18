using System.ComponentModel.DataAnnotations;

namespace Backline.Api.Dtos;

public record ConcertRequest(
    [Required(ErrorMessage = "Title is missing"), StringLength(300, MinimumLength = 1)] string Title,
    DateOnly Date,
    [Required(ErrorMessage = "Venue is missing"), StringLength(200, MinimumLength = 1)] string Venue,
    [MaxLength(100)] string? City,
    [MaxLength(200)] string? Promoter,
    [Range(1, 5)] short Rating,
    [MaxLength(4000)] string? Notes,
    [Length(1, 20)] IReadOnlyList<string> Artists);
