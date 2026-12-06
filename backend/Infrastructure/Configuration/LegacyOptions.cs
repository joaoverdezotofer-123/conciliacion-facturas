namespace tesis.Backend.Infrastructure.Configuration;

/// <summary>
/// Opciones de configuración del canal de integración con el sistema LEGADO (Fase 2), enlazadas
/// desde appsettings.json (sección "Legacy"). Los SP de consulta viven físicamente en la MISMA
/// base de datos "STG" (servidor on-premise "servidor-stg", esquema [dbo]), ya que STG actúa
/// como comunicador/gateway hacia los legados vía Linked Server + OPENQUERY; por eso reutiliza la
/// cadena de conexión "Stg" (no existe una cadena de conexión "Legacy" separada).
/// </summary>
public sealed class LegacyOptions
{
    public const string SectionName = "Legacy";

    /// <summary>
    /// Interruptor Mock↔Real: en <c>false</c> usa <see cref="tesis.Backend.Infrastructure.Legacy.MockLegacyInvoiceRepository"/>;
    /// en <c>true</c> usa <see cref="tesis.Backend.Infrastructure.Legacy.SqlServerLegacyInvoiceRepository"/>.
    /// </summary>
    public bool UseRealSource { get; set; }

    /// <summary>
    /// SP dispatcher de solo lectura (ya creado en STG): recibe rango de FechaTrasaccion + unidad
    /// administrativa + legado opcional, y delega en el SP específico del legado (hoy solo LEGACY_SYS).
    /// </summary>
    public string GeneralStoredProcedureName { get; set; } = "dbo.usp_ConsultaLegadoGeneral";

    /// <summary>Único legado habilitado hoy en el canal de solo lectura.</summary>
    public string DefaultLegacyCode { get; set; } = "LEGACY_SYS";

    /// <summary>
    /// El legado real solo admite consulta por RANGO de fecha (no por documento puntual). Para
    /// <see cref="Application.Interfaces.ILegacyInvoiceRepository.GetAsync"/> cuando NO se conoce la
    /// fecha (<c>InvoiceKey.TransactionDateHint</c> es null) se usa como ventana de búsqueda amplia
    /// [hoy - N días, hoy]. Es la ruta LENTA (escanea todo el rango vía OPENQUERY/base remota): siempre
    /// que sea posible, el llamador debe informar <c>TransactionDateHint</c> para usar
    /// <see cref="HintWindowDays"/> en su lugar.
    /// </summary>
    public int SingleLookupLookbackDays { get; set; } = 365;

    /// <summary>
    /// Ventana (± días) usada cuando SÍ se conoce <c>InvoiceKey.TransactionDateHint</c> (ruta
    /// RÁPIDA): evita escanear todo <see cref="SingleLookupLookbackDays"/> en el legado real.
    /// </summary>
    public int HintWindowDays { get; set; } = 5;

    public int CommandTimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Tamaño (en días) de cada "chunk" en que se divide el rango pedido en <see cref="Application.Interfaces.ILegacyInvoiceRepository.SearchAsync"/>
    /// antes de consultarlo contra el legado real. Rangos largos (p. ej. 31 días) en un único
    /// OPENQUERY pueden agotar <see cref="CommandTimeoutSeconds"/>; dividir en trozos más chicos
    /// reduce el riesgo de timeout por consulta individual.
    /// </summary>
    public int SearchChunkSizeDays { get; set; } = 3;

    /// <summary>
    /// Máximo de "chunks" consultados EN PARALELO contra el legado real. Se acota (no ilimitado)
    /// para no saturar el Linked Server / la capacidad del legado con demasiadas conexiones
    /// concurrentes simultáneas.
    /// </summary>
    public int MaxConcurrentChunks { get; set; } = 3;
}
