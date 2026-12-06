using tesis.Backend.Application.DTOs.Auth;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Common.Exceptions;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.Enums;
using tesis.Backend.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace tesis.Backend.Application.Services;

/// <inheritdoc cref="IUserAdminService"/>
public sealed class UserAdminService(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    IEmailCryptoService emailCrypto,
    IAuditService auditService,
    IOptions<AuthOptions> authOptions) : IUserAdminService
{
    private readonly AuthOptions options = authOptions.Value;

    public async Task<IReadOnlyList<UserSummaryDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var users = await userRepository.GetAllAsync(cancellationToken);

        return users.Select(u => new UserSummaryDto
        {
            Id = u.Id,
            Email = emailCrypto.Decrypt(u.EmailEncrypted),
            Role = u.Role,
            IsActive = u.IsActive,
            MustChangePassword = u.MustChangePassword,
            CreatedAtUtc = u.CreatedAtUtc,
            LastLoginAtUtc = u.LastLoginAtUtc
        }).ToList();
    }

    public async Task<TempPasswordResponseDto> CreateUserAsync(CreateUserRequestDto request, Guid createdByUserId, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = emailCrypto.Normalize(request.Email);
        ValidateEmailDomain(normalizedEmail);

        var emailHash = emailCrypto.Hash(normalizedEmail);
        if (await userRepository.GetByEmailHashAsync(emailHash, cancellationToken) is not null)
        {
            throw new ConflictAppException("Ya existe un usuario registrado con ese correo.");
        }

        var temporaryPassword = Infrastructure.Security.SecureTempPasswordGenerator.Generate(options.TemporaryPasswordLength);

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            EmailEncrypted = emailCrypto.Encrypt(normalizedEmail),
            EmailHash = emailHash,
            PasswordHash = passwordHasher.Hash(temporaryPassword),
            Role = request.Role,
            MustChangePassword = true,
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedByUserId = createdByUserId
        };

        await userRepository.AddAsync(user, cancellationToken);
        await auditService.LogAsync(createdByUserId.ToString(), "admin", "CreateUser", null, null, null, "Exitoso",
            details: $"Usuario creado con rol {request.Role}.", cancellationToken: cancellationToken);

        return new TempPasswordResponseDto { UserId = user.Id, Email = normalizedEmail, TemporaryPassword = temporaryPassword };
    }

    public async Task UpdateUserAsync(Guid userId, UpdateUserRequestDto request, Guid currentUserId, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new NotFoundException("Usuario no encontrado.");

        var willDeactivate = request.IsActive == false;
        var willDowngradeFromAdmin = request.Role.HasValue && request.Role != ApplicationRole.Administrador && user.Role == ApplicationRole.Administrador;

        if (userId == currentUserId && (willDeactivate || willDowngradeFromAdmin))
        {
            throw new ValidationAppException("No puede desactivar su propia cuenta ni quitarse a sí mismo el rol de administrador.");
        }

        if (user.Role == ApplicationRole.Administrador && (willDeactivate || willDowngradeFromAdmin))
        {
            var activeAdmins = await userRepository.CountActiveAdministratorsAsync(cancellationToken);
            if (activeAdmins <= 1)
            {
                throw new ValidationAppException("Debe existir al menos un administrador activo en el sistema.");
            }
        }

        if (request.Role.HasValue)
        {
            user.Role = request.Role.Value;
        }

        if (request.IsActive.HasValue)
        {
            user.IsActive = request.IsActive.Value;
        }

        await userRepository.UpdateAsync(user, cancellationToken);
        await auditService.LogAsync(currentUserId.ToString(), "admin", "UpdateUser", null, null, null, "Exitoso",
            details: $"Usuario {userId}: rol={user.Role}, activo={user.IsActive}.", cancellationToken: cancellationToken);
    }

    public async Task<TempPasswordResponseDto> ResetPasswordAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new NotFoundException("Usuario no encontrado.");

        var temporaryPassword = Infrastructure.Security.SecureTempPasswordGenerator.Generate(options.TemporaryPasswordLength);
        user.PasswordHash = passwordHasher.Hash(temporaryPassword);
        user.MustChangePassword = true;
        user.FailedLoginAttempts = 0;
        user.LockedUntilUtc = null;
        await userRepository.UpdateAsync(user, cancellationToken);

        var decryptedEmail = emailCrypto.Decrypt(user.EmailEncrypted);
        await auditService.LogAsync(userId.ToString(), "admin", "ResetPassword", null, null, null, "Exitoso", cancellationToken: cancellationToken);

        return new TempPasswordResponseDto { UserId = user.Id, Email = decryptedEmail, TemporaryPassword = temporaryPassword };
    }

    private void ValidateEmailDomain(string normalizedEmail)
    {
        var expectedSuffix = "@" + options.AllowedEmailDomain.TrimStart('@').ToLowerInvariant();
        if (!normalizedEmail.EndsWith(expectedSuffix, StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationAppException($"Solo se permiten correos del dominio {expectedSuffix}.");
        }
    }
}
