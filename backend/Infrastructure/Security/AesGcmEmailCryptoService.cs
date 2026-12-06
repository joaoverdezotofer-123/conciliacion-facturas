using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.Security;

/// <summary>
/// Cifra el correo con AES-256-GCM (autenticado, reversible) para almacenamiento en reposo y calcula
/// un hash HMAC-SHA256 determinístico del correo normalizado para usarlo como índice único de búsqueda
/// (login por correo sin tener que desencriptar toda la tabla de usuarios).
/// Formato del texto cifrado (Base64): nonce(12) + tag(16) + ciphertext.
/// </summary>
public sealed class AesGcmEmailCryptoService : IEmailCryptoService
{
    private const int NonceSizeBytes = 12;
    private const int TagSizeBytes = 16;

    private readonly byte[] encryptionKey;
    private readonly byte[] hashKey;

    public AesGcmEmailCryptoService(IOptions<AuthOptions> options)
    {
        var authOptions = options.Value;

        if (string.IsNullOrWhiteSpace(authOptions.EmailEncryptionKey) || string.IsNullOrWhiteSpace(authOptions.EmailHashKey))
        {
            throw new InvalidOperationException(
                "Faltan configurar los secretos 'Auth:EmailEncryptionKey' y/o 'Auth:EmailHashKey'. " +
                "Configúrelos con 'dotnet user-secrets set' (nunca en appsettings.json). " +
                "Puede generar una clave AES-256 válida con: [Convert]::ToBase64String((1..32 | %{Get-Random -Max 256}))");
        }

        encryptionKey = Convert.FromBase64String(authOptions.EmailEncryptionKey);
        if (encryptionKey.Length != 32)
        {
            throw new InvalidOperationException("'Auth:EmailEncryptionKey' debe ser una clave AES-256 (32 bytes) codificada en Base64.");
        }

        hashKey = Convert.FromBase64String(authOptions.EmailHashKey);
    }

    public string Normalize(string email) => email.Trim().ToLowerInvariant();

    public string Encrypt(string normalizedEmail)
    {
        var plainBytes = Encoding.UTF8.GetBytes(normalizedEmail);
        var nonce = RandomNumberGenerator.GetBytes(NonceSizeBytes);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSizeBytes];

        using var aesGcm = new AesGcm(encryptionKey, TagSizeBytes);
        aesGcm.Encrypt(nonce, plainBytes, cipherBytes, tag);

        var result = new byte[NonceSizeBytes + TagSizeBytes + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, result, 0, NonceSizeBytes);
        Buffer.BlockCopy(tag, 0, result, NonceSizeBytes, TagSizeBytes);
        Buffer.BlockCopy(cipherBytes, 0, result, NonceSizeBytes + TagSizeBytes, cipherBytes.Length);

        return Convert.ToBase64String(result);
    }

    public string Decrypt(string cipherText)
    {
        var data = Convert.FromBase64String(cipherText);
        var nonce = data[..NonceSizeBytes];
        var tag = data[NonceSizeBytes..(NonceSizeBytes + TagSizeBytes)];
        var cipherBytes = data[(NonceSizeBytes + TagSizeBytes)..];
        var plainBytes = new byte[cipherBytes.Length];

        using var aesGcm = new AesGcm(encryptionKey, TagSizeBytes);
        aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }

    public string Hash(string normalizedEmail)
    {
        using var hmac = new HMACSHA256(hashKey);
        var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(normalizedEmail));
        return Convert.ToHexString(hashBytes);
    }
}
