using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.DTOs.Auth;

public sealed class CurrentUserDto
{
    public required Guid Id { get; init; }
    public required string Email { get; init; }
    public required ApplicationRole Role { get; init; }
    public required bool MustChangePassword { get; init; }
}
