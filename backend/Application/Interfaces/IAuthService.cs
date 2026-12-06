using tesis.Backend.Application.DTOs.Auth;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Login, cambio de contraseña y perfil del usuario autenticado (Fase 1.2, autenticación local).</summary>
public interface IAuthService
{
    Task<LoginResponseDto> LoginAsync(LoginRequestDto request, string? ipAddress, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto request, CancellationToken cancellationToken = default);

    Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
