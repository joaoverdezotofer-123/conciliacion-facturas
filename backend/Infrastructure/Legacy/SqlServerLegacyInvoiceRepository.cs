using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Models;
using tesis.Backend.Common.Exceptions;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.Legacy;

/// <inheritdoc cref="ILegacyInvoiceRepository"/>
/// <remarks>
/// Fuente real del LEGADO: se consulta a través de STG (SQL Server on-premise, servidor
/// "servidor-stg", base "STG"), que actúa como gateway hacia el legado real (sistema legado) vía
/// Linked Server + OPENQUERY. Ejecuta [dbo].[usp_ConsultaLegadoGeneral] (ya creado por el
/// equipo responsable), que delega en el SP específico del legado (hoy solo LEGACY_SYS).
///
/// Autenticación integrada de Windows (Trusted_Connection): este repositorio NO maneja
/// usuario/contraseña. 100% de solo lectura: nunca ejecuta INSERT/UPDATE/DELETE/DDL.
///
/// Limitación conocida del legado real: SOLO admite consulta por RANGO de FechaTrasaccion (nunca
/// por documento puntual sin fecha). Por eso:
/// - <see cref="SearchAsync"/> (ya trae rango de fechas en <see cref="InvoiceSearchCriteria"/>) se
///   traduce 1 a 1 al SP, sin ninguna ventana artificial.
/// - <see cref="GetAsync"/> (consulta puntual por <see cref="InvoiceKey"/>): si <c>key.TransactionDateHint</c>
///   se conoce, usa una ventana angosta [hint - <see cref="LegacyOptions.HintWindowDays"/>, hint +
///   HintWindowDays] (ruta rápida); si no se conoce, cae a una ventana amplia
///   [hoy - <see cref="LegacyOptions.SingleLookupLookbackDays"/> días, hoy] (ruta lenta: escanea
///   todo el rango vía OPENQUERY y puede agotar el timeout de SQL Server). Siempre filtra el
///   resultado por documento exacto.
/// </remarks>
public sealed class SqlServerLegacyInvoiceRepository : ILegacyInvoiceRepository
{
    private readonly string _connectionString;
    private readonly LegacyOptions _options;
    private readonly IBusinessUnitRepository _businessUnitRepository;
    private readonly IMemoryCache _cache;

    /// <summary>
    /// Duración de la caché en memoria de resultados del legado real (por rango+legado+unidad).
    /// Corta a propósito (los datos del legado pueden cambiar durante el día), solo pensada para
    /// evitar repetir la MISMA consulta lenta (buscar y luego exportar el mismo filtro, o volver
    /// a la misma pantalla) en una ventana corta de minutos.
    /// </summary>
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Índice por documento de las facturas ya traídas por <see cref="SearchAsync"/>: al abrir el
    /// detalle de una fila de la búsqueda, <see cref="GetAsync"/> la toma de aquí sin volver a
    /// ejecutar OPENQUERY contra el legado real.
    /// </summary>
    private static readonly TimeSpan DocumentIndexDuration = TimeSpan.FromMinutes(30);

    private static string DocumentIndexKey(string legacyCode, string businessUnitCode, string documentNumber) =>
        $"legacy-doc:{legacyCode.Trim().ToUpperInvariant()}:{businessUnitCode.Trim()}:{documentNumber.Trim().ToUpperInvariant()}";

    /// <summary>
    /// Ventana permite lanzar N días como una sola consulta OPENQUERY (obligatorio: el legado real
    /// solo admite RANGO de fechas). Para <see cref="SearchAsync"/> se decidió limitar la duración
    /// máxima de la app en la pantalla de búsqueda a 31 días, sección "InvoicesController" -
    /// MaxDateRangeDays, pero de todos modos, si el usuario pide 31 días de un legado con mucho
    /// volumen, un único OPENQUERY puede agotar el timeout. Se divide el rango en "chunks" de
    /// <see cref="LegacyOptions.SearchChunkSizeDays"/> días y se consultan EN PARALELO (acotado a
    /// <see cref="LegacyOptions.MaxConcurrentChunks"/> simultáneos), en vez de un único OPENQUERY
    /// gigante: reduce el riesgo de timeout y, si el legado soporta consultas concurrentes, el
    /// tiempo total de espera baja.
    /// </summary>
    public async Task<IReadOnlyList<LegacyInvoice>> SearchAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        // IMPORTANTE: se resuelve la unidad de negocio UNA SOLA VEZ, antes de lanzar los chunks en
        // paralelo. _businessUnitRepository usa un AppDbContext (Entity Framework) compartido por
        // toda la petición HTTP (Scoped): un DbContext NO admite ser usado desde varios hilos al
        // mismo tiempo. Llamarlo dentro de cada chunk concurrente causaba contención interna de EF
        // Core que terminaba arrastrando también al timeout las consultas SQL del propio legado
        // (root cause del error "Se agotó el tiempo de espera de ejecución" con varios chunks).
        var businessUnitName = await ResolveBusinessUnitNameAsync(criteria.LegacySystemCode, criteria.BusinessUnitCode, cancellationToken);

        var chunks = SplitIntoChunks(criteria.DateFrom, criteria.DateTo, Math.Max(1, _options.SearchChunkSizeDays));

        List<LegacyInvoice> rows;
        if (chunks.Count <= 1)
        {
            rows = await QueryAsync(criteria.DateFrom, criteria.DateTo, criteria.LegacySystemCode, businessUnitName, criteria.BusinessUnitCode, cancellationToken);
        }
        else
        {
            using var semaphore = new SemaphoreSlim(Math.Max(1, _options.MaxConcurrentChunks));

            var tasks = chunks.Select(async chunk =>
            {
                await semaphore.WaitAsync(cancellationToken);
                try
                {
                    return await QueryAsync(chunk.From, chunk.To, criteria.LegacySystemCode, businessUnitName, criteria.BusinessUnitCode, cancellationToken);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            var chunkResults = await Task.WhenAll(tasks);
            rows = chunkResults.SelectMany(r => r).ToList();
        }

        foreach (var row in rows)
        {
            _cache.Set(DocumentIndexKey(criteria.LegacySystemCode, criteria.BusinessUnitCode, row.DocumentNumber), row, DocumentIndexDuration);
        }

        if (!string.IsNullOrWhiteSpace(criteria.DocumentNumber))
        {
            rows = rows.Where(i => i.DocumentNumber.Contains(criteria.DocumentNumber, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(criteria.CustomerIdentification))
        {
            rows = rows.Where(i => i.CustomerIdentification.Contains(criteria.CustomerIdentification, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return rows.OrderBy(i => i.TransactionDate).ToList();
    }

    private async Task<string> ResolveBusinessUnitNameAsync(string legacyCode, string businessUnitCode, CancellationToken cancellationToken)
    {
        var businessUnit = await _businessUnitRepository.GetAsync(legacyCode, businessUnitCode, cancellationToken);
        return businessUnit?.DisplayName ?? businessUnitCode;
    }


    /// <summary>Divide [dateFrom, dateTo] en sub-rangos consecutivos de a lo sumo <paramref name="chunkSizeDays"/> días.</summary>
    private static List<(DateOnly From, DateOnly To)> SplitIntoChunks(DateOnly dateFrom, DateOnly dateTo, int chunkSizeDays)
    {
        var chunks = new List<(DateOnly From, DateOnly To)>();
        var current = dateFrom;

        while (current <= dateTo)
        {
            var chunkEnd = current.AddDays(chunkSizeDays - 1);
            if (chunkEnd > dateTo)
            {
                chunkEnd = dateTo;
            }

            chunks.Add((current, chunkEnd));
            current = chunkEnd.AddDays(1);
        }

        return chunks;
    }

    public SqlServerLegacyInvoiceRepository(
        IConfiguration configuration,
        IOptions<LegacyOptions> options,
        IBusinessUnitRepository businessUnitRepository,
        IMemoryCache cache)
    {
        _connectionString = configuration.GetConnectionString("Stg")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'Stg' en la configuración (el legado se consulta a través de STG).");
        _options = options.Value;
        _businessUnitRepository = businessUnitRepository;
        _cache = cache;
    }

    public async Task<LegacyInvoice?> GetAsync(InvoiceKey key, CancellationToken cancellationToken = default)
    {
        // Ruta INMEDIATA: la factura ya fue traída por una búsqueda reciente.
        if (_cache.TryGetValue(DocumentIndexKey(key.LegacyCode, key.BusinessUnitCode, key.DocumentNumber), out LegacyInvoice? indexed)
            && indexed is not null)
        {
            return indexed;
        }

        var businessUnitName = await ResolveBusinessUnitNameAsync(key.LegacyCode, key.BusinessUnitCode, cancellationToken);
        DateOnly fechaInicial, fechaFinal;

        if (key.TransactionDateHint is { } exactDate)
        {
            // Primero solo el día exacto de la transacción (consulta de 1 día, igual de liviana que
            // un chunk de la búsqueda); la ventana amplia queda solo como respaldo.
            var sameDay = await QueryAsync(exactDate, exactDate, key.LegacyCode, businessUnitName, key.BusinessUnitCode, cancellationToken);
            var match = sameDay.FirstOrDefault(i => string.Equals(i.DocumentNumber, key.DocumentNumber, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }

        if (key.TransactionDateHint is { } hint)
        {
            // Ruta RÁPIDA: se conoce la fecha (p. ej. viene de una fila de búsqueda ya cargada) ->
            // ventana angosta, evita escanear todo el legado real vía OPENQUERY.
            fechaInicial = hint.AddDays(-_options.HintWindowDays);
            fechaFinal = hint.AddDays(_options.HintWindowDays);
        }
        else
        {
            // Ruta LENTA (fallback): no se conoce la fecha -> ventana amplia [hoy - N días, hoy].
            var hoy = DateOnly.FromDateTime(DateTime.Today);
            fechaInicial = hoy.AddDays(-_options.SingleLookupLookbackDays);
            fechaFinal = hoy;
        }

        var rows = await QueryAsync(fechaInicial, fechaFinal, key.LegacyCode, businessUnitName, key.BusinessUnitCode, cancellationToken);

        return rows
            .Where(i => string.Equals(i.DocumentNumber, key.DocumentNumber, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(i => i.TransactionDate)
            .FirstOrDefault();
    }

    private async Task<List<LegacyInvoice>> QueryAsync(
        DateOnly fechaInicial, DateOnly fechaFinal, string legacyCode, string businessUnitName, string businessUnitCode, CancellationToken cancellationToken)
    {
        var cacheKey = $"legacy-query:{legacyCode}:{businessUnitCode}:{fechaInicial:yyyyMMdd}:{fechaFinal:yyyyMMdd}";
        if (_cache.TryGetValue(cacheKey, out List<LegacyInvoice>? cached) && cached is not null)
        {
            return cached;
        }

        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await using var connection = new SqlConnection(_connectionString);
                await connection.OpenAsync(cancellationToken);

                await using var command = connection.CreateCommand();
                command.CommandType = CommandType.StoredProcedure;
                command.CommandText = _options.GeneralStoredProcedureName;
                command.CommandTimeout = _options.CommandTimeoutSeconds;

                command.Parameters.Add(new SqlParameter("@FechaInicial", SqlDbType.Date) { Value = fechaInicial.ToDateTime(TimeOnly.MinValue) });
                command.Parameters.Add(new SqlParameter("@FechaFinal", SqlDbType.Date) { Value = fechaFinal.ToDateTime(TimeOnly.MinValue) });
                command.Parameters.Add(new SqlParameter("@UnidadAdministrativa", SqlDbType.VarChar, 2) { Value = businessUnitCode });
                command.Parameters.Add(new SqlParameter("@Legado", SqlDbType.VarChar, 30) { Value = string.IsNullOrWhiteSpace(legacyCode) ? _options.DefaultLegacyCode : legacyCode });

                var results = new List<LegacyInvoice>();

                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    results.Add(Map(reader, businessUnitName));
                }

                _cache.Set(cacheKey, results, CacheDuration);

                return results;
            }
            catch (SqlException sqlEx) when (attempt < maxAttempts && IsTransient(sqlEx))
            {
                // Espera exponencial breve antes de reintentar (800ms, 1600ms)
                await Task.Delay(TimeSpan.FromMilliseconds(800 * attempt), cancellationToken);
            }
            catch (SqlException sqlEx)
            {
                if (sqlEx.Number is 7302 or 7303 or 7399 || sqlEx.Message.Contains("MSDASQL", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessRuleException(
                        $"El enlace remoto con el sistema legado ({businessUnitName}) se encuentra temporalmente ocupado. Por favor, reintenta la búsqueda en unos segundos.");
                }

                if (sqlEx.Number is -2 or 121 || sqlEx.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessRuleException(
                        $"La consulta al sistema legado ({businessUnitName}) excedió el tiempo límite. Intenta acotar el rango de fechas a un período menor.");
                }

                throw new BusinessRuleException(
                    $"Error al consultar el sistema legado ({businessUnitName}): {sqlEx.Message}");
            }
        }

        return [];
    }

    private static bool IsTransient(SqlException ex)
    {
        // 7303 / 7399 / 7302: OLE DB provider busy/handshake issue
        // 1205: Deadlock
        // -2 / 121: Timeout
        // 10054 / 10060: Conexión cerrada o caída de red
        return ex.Number is 7302 or 7303 or 7399 or 1205 or -2 or 121 or 10054 or 10060
            || ex.Message.Contains("MSDASQL", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase);
    }

    private static LegacyInvoice Map(SqlDataReader reader, string businessUnitName) => new()
    {
        LegacyCode = reader.GetString(reader.GetOrdinal("LegacyCode")),
        BusinessUnitCode = reader.GetString(reader.GetOrdinal("BusinessUnitCode")),
        BusinessUnitName = businessUnitName,
        DocumentNumber = reader.GetString(reader.GetOrdinal("DocumentNumber")),
        TransactionType = reader.IsDBNull(reader.GetOrdinal("TransactionType")) ? string.Empty : reader.GetString(reader.GetOrdinal("TransactionType")),
        CustomerIdentification = reader.IsDBNull(reader.GetOrdinal("CustomerIdentification")) ? string.Empty : reader.GetString(reader.GetOrdinal("CustomerIdentification")),
        CustomerName = reader.IsDBNull(reader.GetOrdinal("CustomerName")) ? string.Empty : reader.GetString(reader.GetOrdinal("CustomerName")),
        TransactionDate = DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("TransactionDate"))),
        AccountingDate = reader.IsDBNull(reader.GetOrdinal("AccountingDate"))
            ? DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("TransactionDate")))
            : DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("AccountingDate"))),
        Currency = reader.IsDBNull(reader.GetOrdinal("Currency")) ? string.Empty : reader.GetString(reader.GetOrdinal("Currency")),
        Subtotal = reader.IsDBNull(reader.GetOrdinal("Subtotal")) ? 0m : reader.GetDecimal(reader.GetOrdinal("Subtotal")),
        Tax = reader.IsDBNull(reader.GetOrdinal("Tax")) ? 0m : reader.GetDecimal(reader.GetOrdinal("Tax")),
        Discount = reader.IsDBNull(reader.GetOrdinal("Discount")) ? 0m : reader.GetDecimal(reader.GetOrdinal("Discount")),
        TotalAmount = reader.IsDBNull(reader.GetOrdinal("TotalAmount")) ? 0m : reader.GetDecimal(reader.GetOrdinal("TotalAmount"))
    };
}
