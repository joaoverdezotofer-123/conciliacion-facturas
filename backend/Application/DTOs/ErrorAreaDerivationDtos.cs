namespace tesis.Backend.Application.DTOs;

/// <summary>Área institucional disponible para derivar un error (lista desplegable del frontend).</summary>
public sealed class AreaOptionDto
{
    public string AreaName { get; init; } = string.Empty;
    public string? ResponsibleRole { get; init; }
    public string? EscalationContact { get; init; }
    public string? EstimatedResolutionTime { get; init; }
}

/// <summary>Solicitud de confirmación o reasignación del área sugerida por el modelo ML.</summary>
public sealed class ErrorAreaDerivationRequestDto
{
    public string? PredictedCategory { get; init; }
    public double? Confidence { get; init; }
    public string? ModelVersion { get; init; }
    public string SuggestedAreaName { get; init; } = string.Empty;
    public string FinalAreaName { get; init; } = string.Empty;
    public string? Comment { get; init; }
}

/// <summary>Decisión de derivación vigente de una factura.</summary>
public sealed class ErrorAreaDerivationDto
{
    public string? PredictedCategory { get; init; }
    public string SuggestedAreaName { get; init; } = string.Empty;
    public string FinalAreaName { get; init; } = string.Empty;
    public bool WasAccepted { get; init; }
    public string? Comment { get; init; }
    public string DecidedByEmail { get; init; } = string.Empty;
    public DateTimeOffset DecidedAtUtc { get; init; }
}
