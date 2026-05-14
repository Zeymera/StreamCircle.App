using System.ComponentModel.DataAnnotations;

namespace StreamCircle.App.Domain.AppSettings;

public sealed record AllowedOriginOption
{
    [Required]
    public ICollection<string> AllowedOrigins { get; init; } = [];
}