namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Sistema legado de origen de las facturas (por ejemplo, un sistema de facturación).
/// Un sistema legado puede tener varias unidades de negocio asociadas (<see cref="BusinessUnit"/>).
/// </summary>
public sealed class LegacySystem
{
    public required int Id { get; init; }
    public required string Code { get; init; }
    public required string DisplayName { get; init; }
    public required bool IsActive { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}
