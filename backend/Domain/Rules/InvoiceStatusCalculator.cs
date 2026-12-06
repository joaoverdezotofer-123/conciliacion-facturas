using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Domain.Rules;

/// <summary>
/// Regla de negocio central del módulo de Trazabilidad y Conciliación.
/// </summary>
/// <remarks>
/// Principio central: el universo de análisis SIEMPRE se obtiene del sistema legado, delimitado
/// por la unidad de negocio. A partir de ahí:
/// <list type="number">
/// <item>Si el documento existe en ERP en la nube, ERP tiene prioridad: se debe conciliar
/// Legado vs ERP (ver <c>ReconciliationService</c>) sin importar si fue o no extraído a STG.</item>
/// <item>Si no existe en ERP pero sí existe un error BI, el estado es <see cref="InvoiceFinalStatus.Error"/>.</item>
/// <item>Si no existe en ERP y tampoco existe error BI, el estado es <see cref="InvoiceFinalStatus.NotAvailable"/>
/// (siempre que haya sido extraída a STG).</item>
/// <item>Si ni siquiera fue extraída a STG (y tampoco existe en ERP), el estado es
/// <see cref="InvoiceFinalStatus.NotExtracted"/>.</item>
/// </list>
/// </remarks>
public static class InvoiceStatusCalculator
{
    /// <summary>
    /// Calcula el estado final de una factura. Devuelve <c>null</c> cuando el documento existe en
    /// ERP en la nube, lo que indica que el estado definitivo debe resolverse mediante la
    /// conciliación de campos Legado vs ERP (Reconciled / Inconsistent), no mediante esta regla.
    /// </summary>
    public static InvoiceFinalStatus? Calculate(bool existsInStg, bool existsInErp, bool hasErpError)
    {
        // CASO 5: si existe en ERP, la evidencia final tiene prioridad; se concilia sin importar STG.
        if (existsInErp)
        {
            return null;
        }

        // CASO 2 / CASO 3: extraída a STG pero no llegó a ERP.
        if (existsInStg)
        {
            return hasErpError ? InvoiceFinalStatus.Error : InvoiceFinalStatus.NotAvailable;
        }

        // CASO 4: ni siquiera fue extraída a STG.
        return InvoiceFinalStatus.NotExtracted;
    }
}
