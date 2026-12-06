using Microsoft.Identity.Web;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.Authentication;

/// <summary>
/// Registro de autenticación JWT contra Microsoft Entra ID mediante Microsoft.Identity.Web.
/// La autenticación queda configurada y disponible, pero los controladores de esta Fase 1
/// no la exigen todavía (ver <see cref="AuthorizationPolicies"/>) hasta contar con
/// credenciales reales de Entra ID.
/// </summary>
public static class AuthenticationServiceCollectionExtensions
{
    public static IServiceCollection AddEntraIdAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EntraIdOptions>(configuration.GetSection(EntraIdOptions.SectionName));
        services.Configure<KeyVaultOptions>(configuration.GetSection(KeyVaultOptions.SectionName));

        services.AddAuthentication(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme)
            .AddMicrosoftIdentityWebApi(configuration.GetSection(EntraIdOptions.SectionName));

        services.AddAuthorization(options => options.AddApplicationPolicies());

        return services;
    }
}
