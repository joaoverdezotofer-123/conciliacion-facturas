using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.CloudErp;

/// <inheritdoc cref="IErpInvoiceErrorRepository"/>
/// <remarks>
/// Fuente real de ERP en la nube: reporte reporte BI "RP_Estado_Facturas_Integracion"
/// (catálogo BI, carpeta /shared/Custom/Integraciones/Receivables), ejecutado remotamente mediante
/// el servicio SOAP público <c>ExternalReportWSSService</c>, con autenticación HTTP Basic.
///
/// Este reporte contiene el histórico de intentos de integración de facturas desde sistemas legados
/// a ERP en la nube, incluyendo errores y detalles del estado de cada documento.
///
/// Parámetros: "UnidadNegocio" (business unit code), "FacturaLegado" (document number),
/// "FechaInicial", "FechaFinal" (date range).
///
/// Columnas esperadas en el HTML:
/// - UN / CodDep: Business Unit Code
/// - FACTURA_LEGADO: Document Number from Legacy System
/// - FECHA_FACTURA: Invoice Date
/// - LEGADO: Legacy System Name
/// - TIPO_TRANSACCION: Transaction Type
/// - NOMBRE_CLIENTE: Customer Name
/// - CEDULA_RUC: Customer ID/RUC
/// - ESTADO: Integration Status (e.g., "No creado", "Creado")
/// - ERROR: Error Message (if any)
/// - LAST_UPDATE_DATE: Last Update Timestamp
/// - TRX_NUMBER: ERP Transaction Number
/// - TRX_DATE: ERP Transaction Date
/// </remarks>
public sealed class CloudErpInvoiceErrorRepository : IErpInvoiceErrorRepository
{
    private string SoapNamespace => _options.SoapNamespace;
    private const string XhtmlNamespace = "http://www.w3.org/1999/xhtml";

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private readonly HttpClient _httpClient;
    private readonly ErpOptions _options;
    private readonly IMemoryCache _cache;

    public CloudErpInvoiceErrorRepository(HttpClient httpClient, IOptions<ErpOptions> options, IMemoryCache cache)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _cache = cache;

        _httpClient.Timeout = TimeSpan.FromSeconds(_options.HttpTimeoutSeconds);
        var basicAuth = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.Username}:{_options.Password}"));
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basicAuth);
    }

    /// <summary>
    /// Índice por unidad+documento de los errores ya traídos en lote (búsqueda por rango): al abrir el
    /// detalle/diagnóstico de una factura de la búsqueda, se evita volver a ejecutar el reporte BI.
    /// </summary>
    private static readonly TimeSpan DocumentIndexDuration = TimeSpan.FromMinutes(30);

    private static string DocumentIndexKey(string businessUnitCode, string documentNumber) =>
        $"erp-error-doc:{businessUnitCode.Trim()}:{documentNumber.Trim().ToUpperInvariant()}";

    public async Task<ErpInvoiceError?> GetLatestAsync(InvoiceKey key, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(DocumentIndexKey(key.BusinessUnitCode, key.DocumentNumber), out ErpInvoiceError? indexed)
            && indexed is not null)
        {
            return indexed;
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var dateFrom = hoy.AddDays(-_options.DefaultLookbackDays);

        var errors = await SearchAsync(dateFrom, hoy, key.BusinessUnitCode, key.DocumentNumber, cancellationToken);

        // Retorna el error más reciente (ordenado por última actualización)
        return errors.OrderByDescending(e => e.LastUpdateDate).FirstOrDefault();
    }

    /// <summary>
    /// Trae TODOS los errores de integración para un rango de fechas y unidad de negocio (SIN documento específico).
    /// Usado en prefetch durante búsquedas en lote para evitar N+1 queries.
    /// </summary>
    public async Task<IReadOnlyList<ErpInvoiceError>> SearchByDateRangeAsync(
        DateOnly dateFrom,
        DateOnly dateTo,
        string businessUnitCode,
        CancellationToken cancellationToken = default)
    {
        // documentNumber=null trae TODOS los errores del rango
        return await SearchAsync(dateFrom, dateTo, businessUnitCode, documentNumber: null, cancellationToken);
    }

    /// <summary>
    /// Ejecuta el reporte de errores de integración y retorna todos los registros encontrados.
    /// Cuando se pide un rango largo sin documento específico, el rango se divide en bloques de
    /// <see cref="ErpOptions.ErrorsSearchChunkSizeDays"/> días que se consultan con un paralelismo
    /// acotado (<see cref="ErpOptions.ErrorsMaxConcurrentChunks"/>): el reporte de un mes completo
    /// supera el timeout HTTP, mientras que cada bloque responde a tiempo y no sobrecarga al ERP.
    /// </summary>
    public async Task<IReadOnlyList<ErpInvoiceError>> SearchAsync(
        DateOnly dateFrom,
        DateOnly dateTo,
        string businessUnitCode,
        string? documentNumber = null,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = RangeCacheKey(businessUnitCode, documentNumber, dateFrom, dateTo);
        if (_cache.TryGetValue(cacheKey, out List<ErpInvoiceError>? cached) && cached is not null)
        {
            return cached;
        }

        var chunkSizeDays = Math.Max(1, _options.ErrorsSearchChunkSizeDays);
        var totalDays = dateTo.DayNumber - dateFrom.DayNumber + 1;
        if (documentNumber is not null || totalDays <= chunkSizeDays)
        {
            // Un solo documento o un rango corto: una única llamada, como antes.
            return await FetchRangeAsync(dateFrom, dateTo, businessUnitCode, documentNumber, cancellationToken);
        }

        var chunks = SplitIntoChunks(dateFrom, dateTo, chunkSizeDays);
        using var semaphore = new SemaphoreSlim(Math.Max(1, _options.ErrorsMaxConcurrentChunks));

        var tasks = chunks.Select(async chunk =>
        {
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                return await FetchRangeAsync(chunk.From, chunk.To, businessUnitCode, documentNumber: null, cancellationToken);
            }
            finally
            {
                semaphore.Release();
            }
        }).ToList();

        // Task.WhenAll conserva el orden de los bloques, así que el resultado queda en orden cronológico.
        var chunkResults = await Task.WhenAll(tasks);
        var merged = chunkResults.SelectMany(r => r).ToList();

        // Caché del rango completo (los bloques ya quedaron cacheados por FetchRangeAsync).
        _cache.Set(cacheKey, merged, CacheDuration);
        return merged;
    }

    private static string RangeCacheKey(string businessUnitCode, string? documentNumber, DateOnly dateFrom, DateOnly dateTo) =>
        $"erp-errors:{businessUnitCode}:{documentNumber}:{dateFrom:yyyyMMdd}:{dateTo:yyyyMMdd}";

    /// <summary>Divide [dateFrom, dateTo] en sub-rangos consecutivos, sin solaparse, de a lo sumo <paramref name="chunkSizeDays"/> días.</summary>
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

    /// <summary>
    /// Ejecuta el reporte para un rango, con caché por rango. Si la llamada se agota o falla por red
    /// se reintenta una vez; los errores de negocio de ERP (credenciales, reporte) no se reintentan.
    /// </summary>
    private async Task<IReadOnlyList<ErpInvoiceError>> FetchRangeAsync(
        DateOnly dateFrom,
        DateOnly dateTo,
        string businessUnitCode,
        string? documentNumber,
        CancellationToken cancellationToken)
    {
        var cacheKey = RangeCacheKey(businessUnitCode, documentNumber, dateFrom, dateTo);
        if (_cache.TryGetValue(cacheKey, out List<ErpInvoiceError>? cached) && cached is not null)
        {
            return cached;
        }

        byte[] reportBytes;
        try
        {
            reportBytes = await RunReportAsync(businessUnitCode, documentNumber, dateFrom, dateTo, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested
                                   && ex is HttpRequestException or TaskCanceledException)
        {
            reportBytes = await RunReportAsync(businessUnitCode, documentNumber, dateFrom, dateTo, cancellationToken);
        }

        var html = Encoding.UTF8.GetString(reportBytes);
        var results = ParseHtmlTable(html);

        _cache.Set(cacheKey, results, CacheDuration);

        if (documentNumber is null)
        {
            foreach (var latest in results
                         .Where(e => !string.IsNullOrWhiteSpace(e.DocumentNumber))
                         .GroupBy(e => DocumentIndexKey(e.BusinessUnitCode, e.DocumentNumber))
                         .Select(g => g.OrderByDescending(e => e.LastUpdateDate).First()))
            {
                // Entre bloques distintos, el índice conserva siempre el error más reciente del documento.
                var indexKey = DocumentIndexKey(latest.BusinessUnitCode, latest.DocumentNumber);
                if (_cache.TryGetValue(indexKey, out ErpInvoiceError? existing)
                    && existing is not null
                    && existing.LastUpdateDate > latest.LastUpdateDate)
                {
                    continue;
                }

                _cache.Set(indexKey, latest, DocumentIndexDuration);
            }
        }

        return results;
    }

    private async Task<byte[]> RunReportAsync(
        string unidadNegocio,
        string? facturaLegado,
        DateOnly fechaInicio,
        DateOnly fechaFin,
        CancellationToken cancellationToken)
    {
        const string reportPath = "/Custom/Integraciones/Receivables/RP_Estado_Facturas_Integracion.xdo";

        var soapBody = BuildRunReportEnvelope(reportPath, unidadNegocio, facturaLegado, fechaInicio, fechaFin);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/xmlpserver/services/ExternalReportWSSService")
        {
            Content = new StringContent(soapBody, Encoding.UTF8, "application/soap+xml")
        };

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        
        // Lee el contenido como bytes para manejar la descompresión manualmente si es necesario
        var responseBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        
        // Si está comprimido con GZIP (magic bytes 1f 8b), descomprimir
        string responseBody;
        if (responseBytes.Length >= 2 && responseBytes[0] == 0x1F && responseBytes[1] == 0x8B)
        {
            using (var compressedStream = new MemoryStream(responseBytes))
            using (var gzipStream = new System.IO.Compression.GZipStream(compressedStream, System.IO.Compression.CompressionMode.Decompress))
            using (var decompressedStream = new MemoryStream())
            {
                await gzipStream.CopyToAsync(decompressedStream, cancellationToken);
                responseBody = Encoding.UTF8.GetString(decompressedStream.ToArray());
            }
        }
        else
        {
            responseBody = Encoding.UTF8.GetString(responseBytes);
        }

        if (!response.IsSuccessStatusCode)
        {
            var errorMsg = ExtractSoapFaultMessage(responseBody);
            if (string.IsNullOrEmpty(errorMsg))
            {
                errorMsg = $"Código HTTP {response.StatusCode}";
            }
            
            throw new InvalidOperationException(
                $"Error al ejecutar el reporte BI 'RP_Estado_Facturas_Integracion': {errorMsg}");
        }

        return ExtractReportBytes(responseBody);
    }

    private string BuildRunReportEnvelope(
        string reportPath,
        string unidadNegocio,
        string? facturaLegado,
        DateOnly fechaInicio,
        DateOnly fechaFin)
    {
        // Parámetros exactos del reporte RP_Estado_Facturas_Integracion
        // Formato de fecha: yyyy-MM-dd (ISO format)
        var parametersList = new List<(string Name, string[] Values)>
        {
            ("VerPayload", ["No"]),
            ("Estado", ["0"]),  // 0 = No creado (solo errores)
            ("UnidadNegocio", [unidadNegocio]),
            ("FacturaLegado", [string.IsNullOrWhiteSpace(facturaLegado) ? "%" : facturaLegado]),
            ("FechaInicial", [fechaInicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)]),
            ("FechaFinal", [fechaFin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)]),
            ("ErrorDetalle", ["%"])
        };

        var sb = new StringBuilder();
        foreach (var (name, values) in parametersList)
        {
            sb.Append("<pub:item>");
            sb.Append($"<pub:name>{System.Security.SecurityElement.Escape(name)}</pub:name>");
            sb.Append("<pub:values>");
            foreach (var value in values)
            {
                sb.Append($"<pub:item>{System.Security.SecurityElement.Escape(value)}</pub:item>");
            }
            sb.Append("</pub:values>");
            sb.Append("</pub:item>");
        }

        return $"""
            <soap12:Envelope xmlns:soap12="http://www.w3.org/2003/05/soap-envelope" xmlns:pub="{SoapNamespace}">
               <soap12:Body>
                  <pub:runReport>
                     <pub:reportRequest>
                        <pub:attributeFormat>{_options.OutputFormat}</pub:attributeFormat>
                        <pub:parameterNameValues>
                           {sb}
                        </pub:parameterNameValues>
                        <pub:reportAbsolutePath>{reportPath}</pub:reportAbsolutePath>
                        <pub:sizeOfDataChunkDownload>-1</pub:sizeOfDataChunkDownload>
                     </pub:reportRequest>
                     <pub:appParams></pub:appParams>
                  </pub:runReport>
               </soap12:Body>
            </soap12:Envelope>
            """;
    }

    private static byte[] ExtractReportBytes(string soapResponse)
    {
        var doc = XDocument.Parse(soapResponse);
        var reportBytesElement = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "reportBytes")
            ?? throw new InvalidOperationException("La respuesta SOAP del reporte BI no contiene 'reportBytes'.");

        return Convert.FromBase64String(reportBytesElement.Value);
    }

    private static string ExtractSoapFaultMessage(string soapResponse)
    {
        try
        {
            var doc = XDocument.Parse(soapResponse);
            var reasonText = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Text")?.Value;
            return reasonText ?? soapResponse;
        }
        catch
        {
            return soapResponse;
        }
    }

    /// <summary>
    /// Parsea la tabla XHTML devuelta por BI Publisher del reporte de errores de integración.
    /// Extrae: UN, FACTURA_LEGADO, FECHA_FACTURA, LEGADO, TIPO_TRANSACCION, NOMBRE_CLIENTE,
    /// CEDULA_RUC, ESTADO, ERROR, LAST_UPDATE_DATE, TRX_NUMBER, TRX_DATE.
    /// </summary>
    private static List<ErpInvoiceError> ParseHtmlTable(string html)
    {
        // Limpia entidades HTML que XDocument no puede parsear directamente.
        html = html
            .Replace("&nbsp;", " ")
            .Replace("&quot;", "\"")
            .Replace("&apos;", "'")
            .Replace("&lt;", "<")
            .Replace("&gt;", ">");

        var doc = XDocument.Parse(html);
        XName Xhtml(string localName) => XName.Get(localName, XhtmlNamespace);

        var table = doc.Descendants(Xhtml("table")).FirstOrDefault();
        if (table is null)
        {
            return [];
        }

        var rows = table.Descendants(Xhtml("tr")).ToList();
        if (rows.Count < 2)
        {
            return [];
        }

        // Extraer encabezados
        var headerCells = ExtractRowCells(rows[0], Xhtml).ToList();
        var columnIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        
        System.Diagnostics.Debug.WriteLine($"DEBUG: Headers found in BI report: {string.Join(" | ", headerCells)}");
        
        for (int i = 0; i < headerCells.Count; i++)
        {
            var normalized = NormalizeColumnName(headerCells[i]);
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                columnIndex[normalized] = i;
                System.Diagnostics.Debug.WriteLine($"DEBUG: Column {i}: '{headerCells[i]}' -> Normalized: '{normalized}'");
            }
        }

        if (columnIndex.Count == 0)
        {
            return [];
        }

        var results = new List<ErpInvoiceError>();

        foreach (var row in rows.Skip(1))
        {
            var cells = ExtractRowCells(row, Xhtml).ToList();
            if (cells.Count == 0)
            {
                continue;
            }

            string Get(string column)
            {
                var normalized = NormalizeColumnName(column);
                return columnIndex.TryGetValue(normalized, out var idx) && idx < cells.Count
                    ? cells[idx]
                    : string.Empty;
            }

            var documentNumber = Get("FACTURA_LEGADO");
            if (string.IsNullOrWhiteSpace(documentNumber))
            {
                continue;
            }

            // El encabezado en BI es "UN / CodDep" (con espacios y mayúsculas)
            var businessUnitCode = Get("UN / CODDEP") ?? Get("UN") ?? Get("CODDEP") ?? "";
            var legacyCode = Get("LEGADO") ?? "";
            var transactionType = Get("TIPO_TRANSACCION") ?? "";
            var status = Get("ESTADO") ?? "";
            var errorMessage = Get("ERROR") ?? "";

            results.Add(new ErpInvoiceError
            {
                BusinessUnitCode = businessUnitCode.Trim(),
                DocumentNumber = documentNumber.Trim(),
                InvoiceDate = ParseDate(Get("FECHA_FACTURA")),
                LegacyCode = legacyCode.Trim(),
                TransactionType = transactionType.Trim(),
                CustomerName = Get("NOMBRE_CLIENTE") ?? "",
                CustomerIdentification = Get("CEDULA_RUC") ?? "",
                Status = status.Trim(),
                OriginalErrorMessage = errorMessage.Trim(),
                LastUpdateDate = ParseDateTime(Get("LAST_UPDATE_DATE")),
                ErpTransactionNumber = Get("TRX_NUMBER"),
                ErpTransactionDate = ParseDate(Get("TRX_DATE"))
            });
        }

        return results;
    }

    private static IEnumerable<string> ExtractRowCells(XElement row, Func<string, XName> Xhtml)
    {
        var cellElements = row.Elements(Xhtml("td")).Concat(row.Elements(Xhtml("th"))).ToList();
        foreach (var cell in cellElements)
        {
            var text = string.Concat(cell.DescendantNodes().OfType<XText>().Select(t => t.Value));
            yield return text.Trim();
        }
    }

    private static string NormalizeColumnName(string columnName) =>
        System.Text.RegularExpressions.Regex.Replace(columnName ?? string.Empty, @"\s+", " ")
            .Trim()
            .ToUpperInvariant();

    private static DateOnly ParseDate(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return default;
        }

        if (DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        if (DateOnly.TryParseExact(value, "dd-MMM-yy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateAlt))
        {
            return dateAlt;
        }

        return default;
    }

    private static DateTimeOffset ParseDateTime(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return default;
        }

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateTime))
        {
            return dateTime;
        }

        // Intenta formato adicional: yyyy-MM-dd HH:mm:ss
        if (DateTime.TryParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            return new DateTimeOffset(dt);
        }

        return default;
    }
}
