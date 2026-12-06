using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.Security;

/// <summary>Emite JWT firmados con HMAC-SHA256 usando el secreto local configurado en <see cref="AuthOptions.JwtSigningKey"/>.</summary>
public sealed class JwtTokenService : IJwtTokenService
{
    private readonly AuthOptions options;
    private readonly SigningCredentials signingCredentials;

    public JwtTokenService(IOptions<AuthOptions> options)
    {
        this.options = options.Value;

        if (string.IsNullOrWhiteSpace(this.options.JwtSigningKey) || this.options.JwtSigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Falta configurar el secreto 'Auth:JwtSigningKey' (mínimo 32 caracteres). " +
                "Configúrelo con 'dotnet user-secrets set' (nunca en appsettings.json).");
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(this.options.JwtSigningKey));
        signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public (string AccessToken, DateTimeOffset ExpiresAtUtc) GenerateToken(AppUser user, string decryptedEmail)
    {
        var expiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(options.AccessTokenLifetimeMinutes);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, decryptedEmail),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim("pwd_reset_required", user.MustChangePassword ? "true" : "false")
        };

        var token = new JwtSecurityToken(
            issuer: options.JwtIssuer,
            audience: options.JwtAudience,
            claims: claims,
            expires: expiresAtUtc.UtcDateTime,
            signingCredentials: signingCredentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAtUtc);
    }
}
