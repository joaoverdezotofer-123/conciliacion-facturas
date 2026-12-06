using Microsoft.AspNetCore.Mvc;
using tesis.Backend.Common.Exceptions;

namespace tesis.Backend.Api.Middleware;

/// <summary>
/// Middleware global de manejo de excepciones. Traduce las excepciones de la
/// aplicación a respuestas <see cref="ProblemDetails"/> consistentes y evita
/// exponer stack traces al frontend.
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException appException)
        {
            logger.LogWarning(appException, "Excepción de aplicación controlada: {Message}", appException.Message);
            await WriteProblemDetailsAsync(context, (int)appException.StatusCode, appException.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Excepción no controlada procesando {Path}", context.Request.Path);

            var detail = environment.IsDevelopment()
                ? exception.ToString()
                : "Ocurrió un error inesperado. Contacte al administrador del sistema.";

            await WriteProblemDetailsAsync(context, StatusCodes.Status500InternalServerError, detail);
        }
    }

    private static async Task WriteProblemDetailsAsync(HttpContext context, int statusCode, string detail)
    {
        var problemDetails = new ProblemDetails
        {
            Type = $"https://httpstatuses.com/{statusCode}",
            Title = "Se produjo un error al procesar la solicitud.",
            Status = statusCode,
            Detail = detail,
            Instance = context.Request.Path
        };

        problemDetails.Extensions["traceId"] = context.TraceIdentifier;

        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = statusCode;

        await context.Response.WriteAsJsonAsync(problemDetails);
    }
}

public static class ExceptionHandlingMiddlewareExtensions
{
    public static IApplicationBuilder UseAppExceptionHandling(this IApplicationBuilder app)
        => app.UseMiddleware<ExceptionHandlingMiddleware>();
}
