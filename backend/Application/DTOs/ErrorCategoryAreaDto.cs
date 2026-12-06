namespace tesis.Backend.Application.DTOs;

/// <summary>
/// DTO con la información institucional del área sugerida para atender y corregir el error de integración.
/// </summary>
public sealed class ErrorCategoryAreaDto
{
    public string CategoryCode { get; init; } = string.Empty;
    public string AreaName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? ResponsibleRole { get; init; }
    public string? EscalationContact { get; init; }
    public string? EstimatedResolutionTime { get; init; }
}
