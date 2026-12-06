namespace tesis.Backend.Domain.ValueObjects;

/// <summary>
/// Clave canónica utilizada en todos los cruces de información de una factura.
/// El matching principal SIEMPRE debe considerar Legado + Unidad de Negocio + Documento,
/// nunca solamente el número de documento (pueden existir varias unidades de negocio
/// asociadas a un mismo sistema legado, e incluso números de documento repetidos entre unidades).
/// </summary>
/// <param name="TransactionType">
/// Tipo de transacción (p. ej. FACTURA / NOTA_CREDITO). Es OPCIONAL y por defecto null: el cruce
/// real contra STG requiere Legado + UnidadNegocio + TipoTransaccion + Documento porque un mismo
/// FacturaLegado puede repetirse entre tipos de transacción distintos (ver
/// backend/sql/usp_ConsultaStgExtraido.sql). Cuando se conoce (por ejemplo, viene de un
/// <c>LegacyInvoice.TransactionType</c> ya consultado), debe propagarse para que el cruce con STG
/// sea exacto; cuando no se conoce (p. ej. la ruta HTTP no lo recibe todavía) se deja en null y el
/// repositorio de STG recurre al desempate por fecha más reciente (comportamiento previo, sin romper nada).
/// </param>
/// <param name="TransactionDateHint">
/// Fecha de transacción conocida (OPCIONAL, default null): el legado real (LEGACY_SYS, vía STG/Linked
/// Server/OPENQUERY hacia base remota) y el SP de verificación de STG SOLO admiten consulta por RANGO
/// de fecha, nunca por documento puntual sin fecha. Cuando el llamador ya conoce la fecha (por
/// ejemplo, el usuario llega al detalle desde una fila de búsqueda que ya trae
/// <c>LegacyInvoice.TransactionDate</c>), debe propagarse aquí para que la consulta puntual use una
/// ventana angosta (rápida) en vez de la ventana amplia por defecto de
/// <see cref="Infrastructure.Configuration.LegacyOptions.SingleLookupLookbackDays"/> (lenta: escanea
/// el legado real completo vía OPENQUERY y puede agotar el timeout de SQL Server, ver incidente de
/// "detalle nunca cargó"). Si no se conoce, se deja en null y se conserva el comportamiento previo.
/// </param>
public sealed record InvoiceKey(string LegacyCode, string BusinessUnitCode, string DocumentNumber, string? TransactionType = null, DateOnly? TransactionDateHint = null)
{
    public override string ToString() =>
        TransactionType is null
            ? $"{LegacyCode}|{BusinessUnitCode}|{DocumentNumber}"
            : $"{LegacyCode}|{BusinessUnitCode}|{TransactionType}|{DocumentNumber}";
}
