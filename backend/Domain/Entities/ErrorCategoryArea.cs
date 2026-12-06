namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Mapeo entre la categoría de error de integración (identificada por el catálogo de reglas o por el modelo ML)
/// y el área funcional/departamental sugerida para su atención y resolución dentro de la institución.
/// Esta entidad permite parametrizar dinámicamente en base de datos qué departamento debe intervenir.
/// </summary>
public sealed class ErrorCategoryArea
{
    public int Id { get; set; }

    /// <summary>Código unívoco de la categoría (ej: ITEM_MAPPING, CUSTOMER_CONFIGURATION, etc.).</summary>
    public required string CategoryCode { get; set; }

    /// <summary>Nombre legible del departamento o área responsable (ej: "Datos Maestros", "Cuentas por Cobrar").</summary>
    public required string AreaName { get; set; }

    /// <summary>Descripción detallada de la responsabilidad del área frente a este tipo de error.</summary>
    public string? Description { get; set; }

    /// <summary>Cargo o rol del responsable principal (ej: "Analista de Catálogos", "Oficial de Cartera").</summary>
    public string? ResponsibleRole { get; set; }

    /// <summary>Buzón o correo de escalamiento departamental (ej: "datos.maestros@example.com").</summary>
    public string? EscalationContact { get; set; }

    /// <summary>Tiempo estimado sugerido para la resolución (ej: "24 horas", "4 horas").</summary>
    public string? EstimatedResolutionTime { get; set; }

    /// <summary>Indica si el mapeo se encuentra activo.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Fecha de creación del registro.</summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Fecha de última modificación.</summary>
    public DateTimeOffset? UpdatedAt { get; set; }
}
