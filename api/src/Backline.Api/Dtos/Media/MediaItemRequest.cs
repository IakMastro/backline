using System.ComponentModel.DataAnnotations;
using Backline.Api.Models;

namespace Backline.Api.Dtos;

/// Body of POST /v1/media and PUT /v1/media/{id} (PUT replaces every field).
public record MediaItemRequest(
    MediaFormat Format,
    [Required(ErrorMessage = "Title is missing"), StringLength(200, MinimumLength = 1)] string Title,
    [Required(ErrorMessage = "Artist is missing"), StringLength(200, MinimumLength = 1)] string Artist,
    [Range(1900, 2100)] int? ReleaseYear,
    [MaxLength(100)] string? Label,
    [MaxLength(50)] string? CatalogNumber,
    DateOnly? AcquiredOn,
    [MaxLength(2000)] string? Notes);
