namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Contrato para la normalización del texto de mensajes de error de integración antes del procesamiento por Machine Learning.
/// </summary>
public interface IErrorTextNormalizer
{
    /// <summary>
    /// Normaliza un mensaje de error original para su vectorización y clasificación por el modelo ML,
    /// preservando semántica y sustituyendo identificadores numéricos y de documentos por tokens genéricos.
    /// </summary>
    /// <param name="rawErrorMessage">Mensaje original tal como se recuperó de la fuente externa (BI / STG).</param>
    /// <returns>Texto normalizado sin datos sensibles y con tokens estructurados.</returns>
    string Normalize(string? rawErrorMessage);
}
