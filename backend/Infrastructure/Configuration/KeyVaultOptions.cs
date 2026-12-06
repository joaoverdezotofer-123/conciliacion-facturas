namespace tesis.Backend.Infrastructure.Configuration;

/// <summary>
/// Opciones de configuración de Azure Key Vault, enlazadas desde appsettings.json
/// (sección "KeyVault"). En desarrollo local puede permanecer deshabilitado.
/// </summary>
public sealed class KeyVaultOptions
{
    public const string SectionName = "KeyVault";

    public bool Enabled { get; set; }
    public string VaultUri { get; set; } = string.Empty;
}
