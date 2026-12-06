using tesis.Backend.Application.DTOs.Auth;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Common.Exceptions;
using tesis.Backend.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace tesis.Backend.Application.Services;

/// <inheritdoc cref="IAuthService"/>
public sealed class AuthService(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    IEmailCryptoService emailCrypto,
    IJwtTokenService jwtTokenService,
    IAuditService auditService,
    IOptions<AuthOptions> authOptions) : IAuthService
{
    private readonly AuthOptions options = authOptions.Value;
    private const int MinPasswordLength = 10;

    public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw new ValidationAppException("Correo y contraseña son obligatorios.");
        }

        var normalizedEmail = emailCrypto.Normalize(request.Email);
        var emailHash = emailCrypto.Hash(normalizedEmail);
        var user = await userRepository.GetByEmailHashAsync(emailHash, cancellationToken);

        // Mensaje siempre genérico: nunca revela si el correo existe, si la cuenta está inactiva o si la
        // contraseña fue incorrecta (evita enumeración de usuarios). El bloqueo temporal sí se informa,
        // porque es información que ya conoce quien tiene la contraseña correcta.
        const string genericError = "Credenciales inválidas.";

        if (user is null)
        {
            await LogLoginAttemptAsync(null, normalizedEmail, "Fallido", "Usuario no encontrado", ipAddress, cancellationToken);
            throw new UnauthorizedAppException(genericError);
        }

        if (!user.IsActive)
        {
            await LogLoginAttemptAsync(user.Id, normalizedEmail, "Fallido", "Cuenta inactiva", ipAddress, cancellationToken);
            throw new UnauthorizedAppException(genericError);
        }

        if (user.LockedUntilUtc is { } lockedUntil && lockedUntil > DateTimeOffset.UtcNow)
        {
            await LogLoginAttemptAsync(user.Id, normalizedEmail, "Bloqueado", "Bloqueo temporal por intentos fallidos", ipAddress, cancellationToken);
            throw new UnauthorizedAppException($"Cuenta bloqueada temporalmente por intentos fallidos. Intente nuevamente después de las {lockedUntil.ToLocalTime():HH:mm}.");
        }

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= options.MaxFailedLoginAttempts)
            {
                user.LockedUntilUtc = DateTimeOffset.UtcNow.AddMinutes(options.LockoutMinutes);
                user.FailedLoginAttempts = 0;
            }

            await userRepository.UpdateAsync(user, cancellationToken);
            await LogLoginAttemptAsync(user.Id, normalizedEmail, "Fallido", "Contraseña incorrecta", ipAddress, cancellationToken);
            throw new UnauthorizedAppException(genericError);
        }

        user.FailedLoginAttempts = 0;
        user.LockedUntilUtc = null;
        user.LastLoginAtUtc = DateTimeOffset.UtcNow;
        await userRepository.UpdateAsync(user, cancellationToken);

        var decryptedEmail = emailCrypto.Decrypt(user.EmailEncrypted);
        var (accessToken, expiresAtUtc) = jwtTokenService.GenerateToken(user, decryptedEmail);

        await LogLoginAttemptAsync(user.Id, normalizedEmail, "Exitoso", null, ipAddress, cancellationToken);

        return new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiresAtUtc,
            Email = decryptedEmail,
            Role = user.Role,
            MustChangePassword = user.MustChangePassword
        };
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto request, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new NotFoundException("Usuario no encontrado.");

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw new UnauthorizedAppException("La contraseña actual no es correcta.");
        }

        ValidatePasswordPolicy(request.NewPassword);

        if (request.NewPassword != request.ConfirmNewPassword)
        {
            throw new ValidationAppException("La confirmación de la nueva contraseña no coincide.");
        }

        if (passwordHasher.Verify(request.NewPassword, user.PasswordHash))
        {
            throw new ValidationAppException("La nueva contraseña debe ser diferente a la actual.");
        }

        user.PasswordHash = passwordHasher.Hash(request.NewPassword);
        user.MustChangePassword = false;
        user.LastPasswordChangeAtUtc = DateTimeOffset.UtcNow;
        await userRepository.UpdateAsync(user, cancellationToken);

        var decryptedEmail = emailCrypto.Decrypt(user.EmailEncrypted);
        await auditService.LogAsync(user.Id.ToString(), decryptedEmail, "ChangePassword", null, null, null, "Exitoso", cancellationToken: cancellationToken);
    }

    public async Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new NotFoundException("Usuario no encontrado.");
        var decryptedEmail = emailCrypto.Decrypt(user.EmailEncrypted);

        return new CurrentUserDto
        {
            Id = user.Id,
            Email = decryptedEmail,
            Role = user.Role,
            MustChangePassword = user.MustChangePassword
        };
    }

    /// <summary>Política de contraseña: mínimo 10 caracteres, mayúscula, minúscula, dígito y símbolo.</summary>
    internal static void ValidatePasswordPolicy(string password)
    {
        if (password.Length < MinPasswordLength)
        {
            throw new ValidationAppException($"La contraseña debe tener al menos {MinPasswordLength} caracteres.");
        }

        if (!password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit) || password.All(char.IsLetterOrDigit))
        {
            throw new ValidationAppException("La contraseña debe incluir mayúsculas, minúsculas, números y al menos un símbolo.");
        }
    }

    private async Task LogLoginAttemptAsync(Guid? userId, string normalizedEmail, string result, string? details, string? ipAddress, CancellationToken cancellationToken)
    {
        var maskedEmail = MaskEmail(normalizedEmail);
        var combinedDetails = (details, ipAddress) switch
        {
            (null, null) => null,
            (null, _) => $"IP: {ipAddress}",
            (_, null) => details,
            _ => $"{details}. IP: {ipAddress}"
        };

        await auditService.LogAsync(userId?.ToString() ?? "desconocido", maskedEmail, "Login", null, null, null, result,
            details: combinedDetails, cancellationToken: cancellationToken);
    }

    /// <summary>Enmascara el correo para la bitácora de auditoría (ej. "ju***@example.com"), evitando exponer el correo completo en logs.</summary>
    private static string MaskEmail(string normalizedEmail)
    {
        var atIndex = normalizedEmail.IndexOf('@');
        if (atIndex <= 1)
        {
            return "***" + normalizedEmail[Math.Max(atIndex, 0)..];
        }

        return string.Concat(normalizedEmail.AsSpan(0, 2), "***", normalizedEmail.AsSpan(atIndex));
    }
}
