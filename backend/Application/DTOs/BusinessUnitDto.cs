namespace tesis.Backend.Application.DTOs;

/// <summary>
/// Unidad de negocio disponible para selección en cascada, una vez elegido el sistema legado.
/// </summary>
public sealed class BusinessUnitDto
{
    public required string Code { get; init; }
    public required string DisplayName { get; init; }
    public required string ErpOrganizationName { get; init; }
}
