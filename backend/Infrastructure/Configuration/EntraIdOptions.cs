namespace tesis.Backend.Infrastructure.Configuration;

/// <summary>
/// Opciones de configuración de Microsoft Entra ID, enlazadas desde appsettings.json
/// (sección "EntraId"). No debe contener secretos embebidos en el código fuente.
/// </summary>
public sealed class EntraIdOptions
{
    public const string SectionName = "EntraId";

    public string TenantId { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string FrontendClientId { get; set; } = string.Empty;
    public string Instance { get; set; } = "https://login.microsoftonline.com/";
}
