namespace tesis.Backend.Application.DTOs;

/// <summary>Sistema legado disponible para selección en el frontend (combo "Sistema origen").</summary>
public sealed class LegacySystemDto
{
    public required string Code { get; init; }
    public required string DisplayName { get; init; }
}
