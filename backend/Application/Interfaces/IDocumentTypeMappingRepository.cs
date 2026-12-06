namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Resuelve la equivalencia del tipo de documento del legado (por ejemplo, factura fiscal vs.
/// factura no fiscal) contra el valor correspondiente en ERP en la nube, de forma específica
/// por sistema legado (ver <see cref="Domain.Entities.DocumentTypeMapping"/>).
/// </summary>
public interface IDocumentTypeMappingRepository
{
    /// <summary>
    /// Devuelve el valor ERP equivalente para <paramref name="legacyValue"/> dentro del sistema legado indicado,
    /// o <c>null</c> si no existe un mapeo activo (en cuyo caso el llamador debe comparar el valor crudo).
    /// </summary>
    Task<string?> ResolveErpValueAsync(string legacySystemCode, string legacyValue, CancellationToken cancellationToken = default);
}
