namespace tesis.Backend.Application.DTOs.Auth;

public sealed class ChangePasswordRequestDto
{
    public required string CurrentPassword { get; init; }
    public required string NewPassword { get; init; }
    public required string ConfirmNewPassword { get; init; }
}
