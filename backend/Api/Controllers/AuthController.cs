using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tesis.Backend.Application.DTOs.Auth;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Infrastructure.Authentication;

namespace tesis.Backend.Api.Controllers;

/// <summary>Inicio de sesión, cambio de contraseña obligatorio y perfil del usuario autenticado (Fase 1.2).</summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginPolicy")]
    [ProducesResponseType<LoginResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto request, CancellationToken cancellationToken)
    {
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var response = await authService.LoginAsync(request, ipAddress, cancellationToken);
        return Ok(response);
    }

    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        await authService.ChangePasswordAsync(userId, request, cancellationToken);
        return NoContent();
    }

    [HttpGet("me")]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var currentUser = await authService.GetCurrentUserAsync(userId, cancellationToken);
        return Ok(currentUser);
    }

    /// <summary>
    /// No invalida el JWT del lado del servidor (no se usa lista de revocación en el piloto): el cliente
    /// simplemente descarta el token almacenado. Este endpoint existe para dejar constancia en la auditoría
    /// y por consistencia de la API con el resto del ciclo de vida de la sesión.
    /// </summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Logout() => NoContent();
}
