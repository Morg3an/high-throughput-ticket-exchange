namespace TicketExchange.Shared;

/// <summary>
/// JWT signing settings, bound from the "Jwt" configuration section.
/// Set via environment variables Jwt__SigningKey, Jwt__Issuer, Jwt__Audience
/// or via dotnet user-secrets for local development.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Minimum signing key length in bytes (HMAC-SHA256).</summary>
    public const int MinSigningKeyBytes = 32;

    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
}
