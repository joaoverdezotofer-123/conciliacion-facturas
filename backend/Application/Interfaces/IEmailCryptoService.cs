namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Cifrado reversible (AES-256-GCM) del correo del usuario para almacenamiento en reposo, más un hash
/// determinístico (HMAC-SHA256) usado como índice único de búsqueda en el login (nunca se recorre/desencripta
/// toda la tabla para encontrar un usuario por correo).
/// </summary>
public interface IEmailCryptoService
{
    /// <summary>Normaliza el correo (recorta espacios y pasa a minúsculas) para que la búsqueda/hash sea consistente.</summary>
    string Normalize(string email);

    string Encrypt(string normalizedEmail);

    string Decrypt(string cipherText);

    string Hash(string normalizedEmail);
}
