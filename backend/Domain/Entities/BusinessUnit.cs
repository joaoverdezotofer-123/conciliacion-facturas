namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Unidad de negocio (dependencia / organización) que pertenece a un
/// <see cref="LegacySystem"/>. Es el segundo eje del universo de análisis: el matching
/// principal de una factura siempre se realiza mediante LegacySystem + BusinessUnit + DocumentNumber.
/// </summary>
/// <remarks>
/// <see cref="ErpOrganizationName"/> permite traducir el código interno de la unidad de negocio
/// (usado en Legado/STG) al nombre de organización tal como aparece en los reportes BI de ERP,
/// evitando comparar directamente un código contra un nombre de organización.
/// </remarks>
public sealed class BusinessUnit
{
    public required int Id { get; init; }
    public required int LegacySystemId { get; init; }
    public required string Code { get; init; }
    public required string DisplayName { get; init; }
    public required string ErpOrganizationName { get; init; }
    public required bool IsActive { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}
