using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Models;

namespace tesis.Backend.Infrastructure.MachineLearning;

/// <summary>
/// Implementación nula/desactivada de <see cref="IIntelligentErrorClassifier"/> cuando MachineLearning.Enabled es false.
/// Garantiza que el backend funcione normalmente y sin overhead cuando la IA está desactivada.
/// </summary>
public sealed class DisabledIntelligentErrorClassifier : IIntelligentErrorClassifier
{
    private static readonly IntelligentErrorPrediction DisabledPrediction = new()
    {
        IsAvailable = false,
        Reason = "El componente de clasificación inteligente está desactivado en la configuración del sistema."
    };

    public Task<IntelligentErrorPrediction> PredictAsync(IntelligentErrorInput input, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(DisabledPrediction);
    }
}
