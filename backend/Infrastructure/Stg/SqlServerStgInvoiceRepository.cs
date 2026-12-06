using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.STG;

/// <inheritdoc cref="IStgInvoiceRepository"/>
/// <remarks>
/// Fuente real de STG: SQL Server on-premise (servidor "servidor-stg", base "STG"), accedido por red
/// interna de la organización (LAN corporativa, sin VPN). Autenticación integrada de Windows
/// (Trusted_Connection): este repositorio NO maneja usuario/contraseña.
///
/// Ejecuta [dbo].[usp_ConsultaStgExtraido] (ya creado en STG por el equipo responsable),
/// que consulta la tabla física [dbo].[facturacionCab] por rango de FechaTrasaccion.
/// Como el SP EXIGE un rango de fechas (no admite consulta por documento puntual sin fecha), esta
/// implementación acota el rango a partir de <c>transactionDateHint</c> cuando se conoce (ventana
/// de ± <see cref="StgOptions.HintWindowDays"/> días), o usa una ventana amplia por defecto
/// (<see cref="StgOptions.DefaultLookbackDays"/>) cuando no se conoce.
///
/// Seguridad por diseño (solo lectura):
/// - Únicamente ejecuta el SP configurado (<see cref="CommandType.StoredProcedure"/>), nunca SQL
///   dinámico ni concatenación de texto.
/// - No ejecuta INSERT/UPDATE/DELETE/DDL.
/// - Recomendado: el login de Windows usado debe tener en STG ÚNICAMENTE <c>GRANT EXECUTE</c>
///   sobre los SP de este canal (ver bloque GRANT comentado en los scripts .sql), no acceso
///   directo de lectura/escritura a tablas.
///
/// Cruce real: Legado + UnidadNegocio + TipoTransaccion + Documento. <see cref="InvoiceKey"/> ya
/// incluye <c>TransactionType</c> (opcional, default null): cuando el llamador lo conoce (p. ej.
/// viene de un <c>LegacyInvoice.TransactionType</c> ya consultado), se envía tal cual al SP como
/// <c>@TipoTransaccion</c> y el cruce es exacto. Si no se conoce (queda en null), el SP no filtra
/// por tipo y, si devuelve más de una fila para el mismo documento (p. ej. FACTURA + NOTA_CREDITO),
/// se conserva el comportamiento previo: se toma la más reciente por FechaTrasaccion.
/// </remarks>
public sealed class SqlServerStgInvoiceRepository : IStgInvoiceRepository
{
    private readonly string _connectionString;
    private readonly StgOptions _options;
    private readonly IMemoryCache _cache;

    /// <summary>Ver comentario equivalente en SqlServerLegacyInvoiceRepository.CacheDuration.</summary>
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public SqlServerStgInvoiceRepository(IConfiguration configuration, IOptions<StgOptions> options, IMemoryCache cache)
    {
        _connectionString = configuration.GetConnectionString("Stg")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'Stg' en la configuración.");
        _options = options.Value;
        _cache = cache;
    }

    public async Task<StgInvoice?> GetAsync(InvoiceKey key, DateOnly? transactionDateHint = null, CancellationToken cancellationToken = default)
    {
        DateOnly fechaInicial, fechaFinal;
        var hoy = DateOnly.FromDateTime(DateTime.Today);

        if (transactionDateHint is { } hint)
        {
            fechaInicial = hint.AddDays(-_options.HintWindowDays);
            fechaFinal = hint.AddDays(_options.HintWindowDays);
        }
        else
        {
            fechaInicial = hoy.AddDays(-_options.DefaultLookbackDays);
            fechaFinal = hoy;
        }

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandType = CommandType.StoredProcedure;
        command.CommandText = _options.StoredProcedureName;
        command.CommandTimeout = _options.CommandTimeoutSeconds;

        command.Parameters.Add(new SqlParameter("@FechaInicial", SqlDbType.Date) { Value = fechaInicial.ToDateTime(TimeOnly.MinValue) });
        command.Parameters.Add(new SqlParameter("@FechaFinal", SqlDbType.Date) { Value = fechaFinal.ToDateTime(TimeOnly.MinValue) });
        command.Parameters.Add(new SqlParameter("@Legado", SqlDbType.VarChar, 30) { Value = key.LegacyCode });
        command.Parameters.Add(new SqlParameter("@UnidadAdministrativa", SqlDbType.VarChar, 2) { Value = key.BusinessUnitCode });
        command.Parameters.Add(new SqlParameter("@TipoTransaccion", SqlDbType.VarChar, 30) { Value = (object?)key.TransactionType ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@FacturaLegado", SqlDbType.VarChar, 40) { Value = key.DocumentNumber });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        StgInvoice? best = null;
        while (await reader.ReadAsync(cancellationToken))
        {
            var candidate = Map(reader);

            // Si hay más de una fila (mismo documento, distinto TipoTransaccion), se prioriza la
            // más reciente por fecha de transacción (ver limitación documentada arriba).
            if (best is null || candidate.TransactionDate >= best.TransactionDate)
            {
                best = candidate;
            }
        }

        return best;
    }

    public async Task<IReadOnlyList<StgInvoice>> SearchAsync(DateOnly dateFrom, DateOnly dateTo, string legacyCode, string businessUnitCode, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"stg-search:{legacyCode}:{businessUnitCode}:{dateFrom:yyyyMMdd}:{dateTo:yyyyMMdd}";
        if (_cache.TryGetValue(cacheKey, out List<StgInvoice>? cached) && cached is not null)
        {
            return cached;
        }

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandType = CommandType.StoredProcedure;
        command.CommandText = _options.StoredProcedureName;
        command.CommandTimeout = _options.CommandTimeoutSeconds;

        command.Parameters.Add(new SqlParameter("@FechaInicial", SqlDbType.Date) { Value = dateFrom.ToDateTime(TimeOnly.MinValue) });
        command.Parameters.Add(new SqlParameter("@FechaFinal", SqlDbType.Date) { Value = dateTo.ToDateTime(TimeOnly.MinValue) });
        command.Parameters.Add(new SqlParameter("@Legado", SqlDbType.VarChar, 30) { Value = legacyCode });
        command.Parameters.Add(new SqlParameter("@UnidadAdministrativa", SqlDbType.VarChar, 2) { Value = businessUnitCode });
        command.Parameters.Add(new SqlParameter("@TipoTransaccion", SqlDbType.VarChar, 30) { Value = DBNull.Value });
        command.Parameters.Add(new SqlParameter("@FacturaLegado", SqlDbType.VarChar, 40) { Value = DBNull.Value });

        var results = new List<StgInvoice>();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(Map(reader));
        }

        _cache.Set(cacheKey, results, CacheDuration);

        return results;
    }

    private static StgInvoice Map(SqlDataReader reader) => new()
    {
        Id = reader.GetString(reader.GetOrdinal("Id")),
        LegacyCode = reader.GetString(reader.GetOrdinal("LegacyCode")),
        BusinessUnitCode = reader.GetString(reader.GetOrdinal("BusinessUnitCode")),
        TransactionType = reader.IsDBNull(reader.GetOrdinal("TransactionType")) ? string.Empty : reader.GetString(reader.GetOrdinal("TransactionType")),
        DocumentNumber = reader.GetString(reader.GetOrdinal("DocumentNumber")),
        IntegrationOrigin = reader.IsDBNull(reader.GetOrdinal("IntegrationOrigin")) ? string.Empty : reader.GetString(reader.GetOrdinal("IntegrationOrigin")),
        CustomerIdentification = reader.IsDBNull(reader.GetOrdinal("CustomerIdentification")) ? string.Empty : reader.GetString(reader.GetOrdinal("CustomerIdentification")),
        TransactionDate = DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("TransactionDate"))),
        TotalAmount = reader.IsDBNull(reader.GetOrdinal("TotalAmount")) ? 0m : reader.GetDecimal(reader.GetOrdinal("TotalAmount")),
        StgStatusRaw = reader.IsDBNull(reader.GetOrdinal("StgStatusRaw")) ? string.Empty : reader.GetString(reader.GetOrdinal("StgStatusRaw")),
        LoadDate = DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("LoadDate"))),
        ProcessDate = reader.IsDBNull(reader.GetOrdinal("ProcessDate"))
            ? null
            : DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("ProcessDate")))
    };
}
