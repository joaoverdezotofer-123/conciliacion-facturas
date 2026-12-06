using Microsoft.AspNetCore.Authorization;
using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Infrastructure.Authentication;

/// <summary>
/// Políticas de autorización por rol (Fase 1.2, autenticación local). Todo endpoint sin
/// <c>[AllowAnonymous]</c> exige por defecto un usuario autenticado (ver <c>FallbackPolicy</c> en
/// <see cref="LocalJwtAuthenticationServiceCollectionExtensions"/>); estas políticas se usan para
/// restringir además por rol:
/// <list type="bullet">
/// <item><description><see cref="Administracion"/>: solo Administrador (gestión de usuarios).</description></item>
/// <item><description><see cref="Operacion"/>: Administrador o Usuario (reprocesamiento individual/masivo).</description></item>
/// <item><description>Lectura (búsqueda, detalle, conciliación, exportación, dashboard, auditoría): cualquier rol autenticado, no requiere política adicional.</description></item>
/// </list>
/// </summary>
public static class AuthorizationPolicies
{
    public const string Administracion = nameof(ApplicationRole.Administrador);
    public const string Operacion = "Operacion";

    public static void AddApplicationPolicies(this AuthorizationOptions options)
    {
        options.AddPolicy(Administracion, policy => policy.RequireRole(nameof(ApplicationRole.Administrador)));
        options.AddPolicy(Operacion, policy => policy.RequireRole(nameof(ApplicationRole.Administrador), nameof(ApplicationRole.Usuario)));
    }
}
