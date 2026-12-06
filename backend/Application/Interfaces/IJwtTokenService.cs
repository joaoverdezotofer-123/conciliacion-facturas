using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Emisión de JWT firmados localmente (HMAC) para la sesión del usuario autenticado.</summary>
public interface IJwtTokenService
{
    (string AccessToken, DateTimeOffset ExpiresAtUtc) GenerateToken(AppUser user, string decryptedEmail);
}
