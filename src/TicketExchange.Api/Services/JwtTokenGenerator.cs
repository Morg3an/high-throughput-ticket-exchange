namespace TicketExchange.Api.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using TicketExchange.Shared;

/// <summary>
/// Utility for generating JWT tokens (used by load tests and development).
/// </summary>
public static class JwtTokenGenerator
{
    public static string GenerateToken(string userId, string name = "test-user")
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(Constants.JwtSecretKey);
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", userId),
                new Claim("name", name)
            }),
            Expires = DateTime.UtcNow.AddHours(24),
            Issuer = Constants.JwtIssuer,
            Audience = Constants.JwtAudience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key),
                SecurityAlgorithms.HmacSha256Signature
            )
        };
        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }
}
