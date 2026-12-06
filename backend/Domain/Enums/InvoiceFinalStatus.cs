namespace tesis.Backend.Domain.Enums;

/// <summary>
/// Estado final calculado para una factura al comparar el sistema legado contra ERP en la nube,
/// considerando además el estado de extracción en STG y la existencia de errores del ERP.
/// </summary>
public enum InvoiceFinalStatus
{
    /// <summary>Existe en legado y en ERP y todos los campos relevantes coinciden.</summary>
    Reconciled,

    /// <summary>Existe en legado y en ERP pero algún campo relevante no coincide.</summary>
    Inconsistent,

    /// <summary>Existe en legado, fue extraída a STG, pero no llegó a ERP y existe un error BI que lo explica.</summary>
    Error,

    /// <summary>Existe en legado y fue extraída a STG, pero no está en ERP y tampoco existe un error BI conocido.</summary>
    NotAvailable,

    /// <summary>Existe en legado pero no fue extraída a STG (ni tampoco existe en ERP).</summary>
    NotExtracted,

    /// <summary>Existe en ERP pero aún no ha sido extraída a Legacy (nuevo documento, enviado a ERP para ser procesado).</summary>
    SentToErpPendingLegacy
}
