using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.Authentication;

/// <summary>
/// Autenticación JWT local (Fase 1.2, piloto). Reemplaza a Microsoft Entra ID (<see cref="AuthenticationServiceCollectionExtensions"/>,
/// evaluado y descartado explícitamente para el piloto por complejidad de administración del tenant —
///. Los tokens se emiten con <c>IJwtTokenService</c> tras un login local contra la
/// tabla de usuarios propia (correo/contraseña, sin autorregistro).
/// </summary>
public static class LocalJwtAuthenticationServiceCollectionExtensions
{
    public static IServiceCollection AddLocalJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));

        var authSection = configuration.GetSection(AuthOptions.SectionName);
        var signingKey = authSection[nameof(AuthOptions.JwtSigningKey)];
        var issuer = authSection[nameof(AuthOptions.JwtIssuer)] ?? "tesis.Backend";
        var audience = authSection[nameof(AuthOptions.JwtAudience)] ?? "tesis.Frontend";

        if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Falta configurar el secreto 'Auth:JwtSigningKey' (mínimo 32 caracteres) antes de iniciar la aplicación. " +
                "Configúrelo con 'dotnet user-secrets set Auth:JwtSigningKey \"<valor>\"' (nunca en appsettings.json).");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1)
                };
            });

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            options.AddApplicationPolicies();
        });

        return services;
    }
}
