namespace tesis.Backend.Infrastructure.Configuration;

/// <summary>
/// Opciones de configuración del canal de integración con STG (Fase 2), enlazadas desde
/// appsettings.json (sección "Stg"). STG es un comunicador on-premise (SQL Server, servidor
/// "servidor-stg", base "STG"): NO define el universo de facturas, solo indica si una factura del
/// legado ya fue extraída (tabla física [dbo].[facturacionCab]).
/// </summary>
public sealed class StgOptions
{
    public const string SectionName = "Stg";

    /// <summary>
    /// Interruptor Mock↔Real: en <c>false</c> usa <see cref="tesis.Backend.Infrastructure.STG.MockStgInvoiceRepository"/>
    /// (datos simulados en memoria); en <c>true</c> usa <see cref="tesis.Backend.Infrastructure.STG.SqlServerStgInvoiceRepository"/>
    /// contra el SQL Server real de STG.
    /// </summary>
    public bool UseRealSource { get; set; }

    /// <summary>
    /// Nombre completo (esquema.procedimiento) del SP de solo lectura, ya creado en STG, que
    /// consulta [dbo].[facturacionCab] por rango de FechaTrasaccion (parámetros:
    /// @FechaInicial, @FechaFinal, @Legado, @UnidadAdministrativa, @TipoTransaccion,
    /// @FacturaLegado — todos opcionales salvo las fechas).
    /// </summary>
    public string StoredProcedureName { get; set; } = "dbo.usp_ConsultaStgExtraido";

    /// <summary>
    /// Al consultar una factura puntual (<see cref="Application.Interfaces.IStgInvoiceRepository.GetAsync"/>)
    /// con una fecha de transacción conocida (<c>transactionDateHint</c>), se acota el rango
    /// enviado al SP a [fecha - N, fecha + N] días, para evitar recorrer todo el histórico.
    /// </summary>
    public int HintWindowDays { get; set; } = 5;

    /// <summary>
    /// Si NO se conoce la fecha de transacción (<c>transactionDateHint</c> es <c>null</c>), se usa
    /// como ventana de búsqueda [hoy - N días, hoy]. Ajustar según el volumen real de STG.
    /// </summary>
    public int DefaultLookbackDays { get; set; } = 365;

    public int CommandTimeoutSeconds { get; set; } = 30;
}
