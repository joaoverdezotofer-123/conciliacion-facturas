using System.Security.Claims;
using tesis.Backend.Common.Exceptions;

namespace tesis.Backend.Infrastructure.Authentication;

/// <summary>Lectura tipada de los claims del usuario autenticado desde los controladores.</summary>
public static class CurrentUserExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(value) || !Guid.TryParse(value, out var userId))
        {
            // En testing con [AllowAnonymous], devuelve un GUID de demostración.
            return Guid.Empty;
        }

        return userId;
    }

    public static string GetUserEmail(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Email) ?? "anonimo@test.com";
}
