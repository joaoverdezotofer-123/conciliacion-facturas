using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tesis.Backend.Application.DTOs.Auth;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Infrastructure.Authentication;

namespace tesis.Backend.Api.Controllers.Admin;

/// <summary>
/// Administración de usuarios del módulo (Fase 1.2). Solo accesible al rol Administrador: alta de cuentas
/// (no existe autorregistro pública), listado, cambio de rol/estado y restablecimiento de contraseña.
/// </summary>
[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = "Administrador")]
public sealed class UsersController(IUserAdminService userAdminService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<UserSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserSummaryDto>>> GetAll(CancellationToken cancellationToken)
    {
        var users = await userAdminService.GetAllAsync(cancellationToken);
        return Ok(users);
    }

    /// <summary>
    /// Crea un usuario con contraseña temporal. La contraseña se devuelve UNA sola vez en la respuesta;
    /// el administrador debe comunicarla al usuario por un canal seguro fuera de la aplicación.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<TempPasswordResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TempPasswordResponseDto>> Create([FromBody] CreateUserRequestDto request, CancellationToken cancellationToken)
    {
        var createdByUserId = User.GetUserId();
        var result = await userAdminService.CreateUserAsync(request, createdByUserId, cancellationToken);
        return CreatedAtAction(nameof(GetAll), new { }, result);
    }

    [HttpPatch("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateUserRequestDto request, CancellationToken cancellationToken)
    {
        var currentUserId = User.GetUserId();
        await userAdminService.UpdateUserAsync(id, request, currentUserId, cancellationToken);
        return NoContent();
    }

    /// <summary>Genera una nueva contraseña temporal para el usuario y exige cambio en el próximo inicio de sesión.</summary>
    [HttpPost("{id:guid}/reset-password")]
    [ProducesResponseType<TempPasswordResponseDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TempPasswordResponseDto>> ResetPassword(Guid id, CancellationToken cancellationToken)
    {
        var result = await userAdminService.ResetPasswordAsync(id, cancellationToken);
        return Ok(result);
    }
}
