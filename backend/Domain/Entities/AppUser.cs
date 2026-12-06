using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Usuario local del piloto (Fase 1.2). No existe autorregistro: solo un <see cref="ApplicationRole.Administrador"/>
/// puede crear cuentas, siempre restringidas al dominio de correo permitido (parametrizable, por defecto
/// <c>@example.com</c>). El correo se guarda cifrado (<see cref="EmailEncrypted"/>) y además se guarda un
/// hash determinístico (<see cref="EmailHash"/>) usado como índice único para poder ubicar al usuario en el
/// login sin necesidad de desencriptar todos los registros. La contraseña nunca se guarda en texto plano ni
/// cifrada de forma reversible: se guarda su hash (PBKDF2-HMACSHA256 con sal aleatoria), que no puede revertirse.
/// </summary>
public sealed class AppUser
{
    public Guid Id { get; set; }

    /// <summary>Correo cifrado con AES-GCM (reversible, solo el backend puede desencriptarlo con la clave de secretos).</summary>
    public string EmailEncrypted { get; set; } = string.Empty;

    /// <summary>Hash HMAC-SHA256 del correo normalizado (minúsculas, sin espacios). Único; usado para localizar al usuario en el login.</summary>
    public string EmailHash { get; set; } = string.Empty;

    /// <summary>Hash PBKDF2-HMACSHA256 de la contraseña (no reversible). Nunca se guarda la contraseña en texto plano.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public ApplicationRole Role { get; set; }

    /// <summary>true cuando el usuario debe cambiar su contraseña antes de poder usar el resto del sistema (alta inicial o restablecimiento por el administrador).</summary>
    public bool MustChangePassword { get; set; } = true;

    /// <summary>Permite al administrador revocar el acceso sin eliminar el registro (preserva la integridad referencial de auditoría).</summary>
    public bool IsActive { get; set; } = true;

    public int FailedLoginAttempts { get; set; }

    /// <summary>Si tiene valor y es mayor a la hora actual, el login queda bloqueado temporalmente por intentos fallidos.</summary>
    public DateTimeOffset? LockedUntilUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public DateTimeOffset? LastLoginAtUtc { get; set; }

    public DateTimeOffset? LastPasswordChangeAtUtc { get; set; }
}
