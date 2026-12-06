using tesis.Backend.Application.Models;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Contrato para el componente de clasificación inteligente de errores de integración basado en Machine Learning.
/// </summary>
public interface IIntelligentErrorClassifier
{
    /// <summary>
    /// Ejecuta la inferencia del modelo ML sobre los datos del error de integración.
    /// </summary>
    /// <param name="input">Datos del error a clasificar.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns>Resultado con categoría predicha, nivel de confianza y evaluación de revisión manual.</returns>
    Task<IntelligentErrorPrediction> PredictAsync(IntelligentErrorInput input, CancellationToken cancellationToken = default);
}
