using System.ComponentModel.DataAnnotations;

namespace AscentService.Infrastructure.ExternalServices;

public sealed class RelationshipDirectoryOptions
{
    public const string SectionName = "RelationshipDirectory";

    [Required]
    public Uri BaseAddress { get; init; } = null!;

    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(3);
}
