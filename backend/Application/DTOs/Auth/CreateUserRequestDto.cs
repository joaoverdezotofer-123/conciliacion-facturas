using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.DTOs.Auth;

/// <summary>Alta de usuario por el Administrador. No existe endpoint de autorregistro pública.</summary>
public sealed class CreateUserRequestDto
{
    public required string Email { get; init; }
    public required ApplicationRole Role { get; init; }
}
