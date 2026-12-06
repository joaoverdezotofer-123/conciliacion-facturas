using tesis.Backend.Application.DTOs.Auth;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Administración de usuarios (solo rol Administrador): alta de cuentas (sin autorregistro pública),
/// listado, cambio de rol/estado y restablecimiento de contraseña.
/// </summary>
public interface IUserAdminService
{
    Task<IReadOnlyList<UserSummaryDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<TempPasswordResponseDto> CreateUserAsync(CreateUserRequestDto request, Guid createdByUserId, CancellationToken cancellationToken = default);

    Task UpdateUserAsync(Guid userId, UpdateUserRequestDto request, Guid currentUserId, CancellationToken cancellationToken = default);

    Task<TempPasswordResponseDto> ResetPasswordAsync(Guid userId, CancellationToken cancellationToken = default);
}
