using System.Security.Cryptography;
using tesis.Backend.Application.Interfaces;

namespace tesis.Backend.Infrastructure.Security;

/// <summary>
/// Hash de contraseñas con PBKDF2-HMACSHA256, sal aleatoria de 16 bytes por usuario y 210 000
/// iteraciones (recomendación OWASP 2023 para PBKDF2-SHA256). Formato almacenado:
/// "{iteraciones}.{saltBase64}.{hashBase64}". La verificación usa comparación en tiempo constante
/// para evitar ataques de temporización.
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int Iterations = 210_000;
    private const int SaltSizeBytes = 16;
    private const int KeySizeBytes = 32;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySizeBytes);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public bool Verify(string password, string hash)
    {
        var parts = hash.Split('.', 3);
        if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations))
        {
            return false;
        }

        var salt = Convert.FromBase64String(parts[1]);
        var expectedKey = Convert.FromBase64String(parts[2]);
        var actualKey = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedKey.Length);

        return CryptographicOperations.FixedTimeEquals(actualKey, expectedKey);
    }
}
