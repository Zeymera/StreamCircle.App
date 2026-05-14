using System.ComponentModel.DataAnnotations;

namespace StreamCircle.App.Domain.AppSettings;

public sealed record JwtSecurityTokenOption
{
    [Required]
    public string SigningKey { get; set; } = string.Empty;

    [Required]
    public string Issuer { get; set; } = string.Empty;
    [Required]
    public string Audience { get; set; } = string.Empty;
}
