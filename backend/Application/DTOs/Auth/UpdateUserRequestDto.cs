using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.DTOs.Auth;

public sealed class UpdateUserRequestDto
{
    public ApplicationRole? Role { get; init; }
    public bool? IsActive { get; init; }
}
