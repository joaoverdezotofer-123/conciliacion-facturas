namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Hashing de contraseñas con PBKDF2-HMACSHA256 y sal aleatoria por usuario. Un-vía (no reversible):
/// nunca existe una operación de "desencriptar" contraseña, solo <see cref="Verify"/> para comparar.
/// </summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}
