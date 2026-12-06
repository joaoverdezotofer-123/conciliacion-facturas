namespace tesis.Backend.Application.DTOs.Auth;

/// <summary>
/// Contraseña temporal generada por el sistema al crear un usuario o al restablecer su contraseña.
/// Se devuelve UNA sola vez en esta respuesta; no queda almacenada en texto plano en ningún lugar
/// (solo su hash). El administrador debe comunicarla al usuario por un canal seguro fuera de la aplicación.
/// </summary>
public sealed class TempPasswordResponseDto
{
    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string TemporaryPassword { get; init; }
}
