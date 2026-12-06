namespace tesis.Backend.Infrastructure.Configuration;

/// <summary>
/// Opciones de configuración del módulo de autenticación local (Fase 1.2), enlazadas desde
/// appsettings.json (sección "Auth"). Los valores realmente secretos (<see cref="JwtSigningKey"/>,
/// <see cref="EmailEncryptionKey"/>, <see cref="EmailHashKey"/>) deben configurarse SIEMPRE mediante
/// <c>dotnet user-secrets</c> (desarrollo) o el mecanismo de secretos del entorno de despliegue —
/// nunca deben quedar con un valor real en este archivo ni subirse al control de versiones.
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Dominio de correo permitido para crear usuarios (parametrizable). Por defecto "example.com".</summary>
    public string AllowedEmailDomain { get; set; } = "example.com";

    public string JwtIssuer { get; set; } = "tesis.Backend";
    public string JwtAudience { get; set; } = "tesis.Frontend";

    /// <summary>Secreto simétrico para firmar los JWT (HMAC-SHA256). Mínimo 32 caracteres. NUNCA hardcodear un valor real aquí.</summary>
    public string JwtSigningKey { get; set; } = string.Empty;

    public int AccessTokenLifetimeMinutes { get; set; } = 480;

    /// <summary>Clave AES-256 en Base64 (32 bytes) usada para cifrar/descifrar el correo. NUNCA hardcodear un valor real aquí.</summary>
    public string EmailEncryptionKey { get; set; } = string.Empty;

    /// <summary>Clave HMAC en Base64 usada para calcular el hash determinístico de búsqueda del correo. NUNCA hardcodear un valor real aquí.</summary>
    public string EmailHashKey { get; set; } = string.Empty;

    public int MaxFailedLoginAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    public int TemporaryPasswordLength { get; set; } = 12;

    public int LoginRateLimitPermitLimit { get; set; } = 10;

    public int LoginRateLimitWindowSeconds { get; set; } = 60;
}
