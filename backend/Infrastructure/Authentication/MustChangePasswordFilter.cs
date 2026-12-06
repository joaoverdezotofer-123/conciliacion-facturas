using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace tesis.Backend.Infrastructure.Authentication;

/// <summary>
/// Filtro global: si el token indica que el usuario debe cambiar su contraseña (alta inicial o
/// restablecimiento por el administrador), bloquea cualquier endpoint que no sea el de cambio de
/// contraseña / perfil / logout, devolviendo 403. Evita que una cuenta con contraseña temporal
/// pueda usar el resto del sistema sin antes fijar una contraseña propia.
/// </summary>
public sealed class MustChangePasswordFilter : IAsyncActionFilter
{
    private static readonly (string Controller, string Action)[] AllowedWhilePendingChange =
    [
        ("Auth", "ChangePassword"),
        ("Auth", "Me"),
        ("Auth", "Logout")
    ];

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;

        if (user.Identity?.IsAuthenticated == true &&
            user.FindFirst("pwd_reset_required")?.Value == "true" &&
            context.ActionDescriptor is ControllerActionDescriptor descriptor &&
            !AllowedWhilePendingChange.Any(a => a.Controller == descriptor.ControllerName && a.Action == descriptor.ActionName))
        {
            context.Result = new Microsoft.AspNetCore.Mvc.ObjectResult(new Microsoft.AspNetCore.Mvc.ProblemDetails
            {
                Title = "Debe cambiar su contraseña.",
                Detail = "Su contraseña es temporal. Debe establecer una nueva contraseña antes de continuar usando el sistema.",
                Status = StatusCodes.Status403Forbidden
            })
            { StatusCode = StatusCodes.Status403Forbidden };
            return;
        }

        await next();
    }
}
