using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.CloudErp;

/// <inheritdoc cref="IErpInvoiceRepository"/>
/// <remarks>
/// Fuente real de ERP en la nube: reporte reporte BI "RP_Documentos_Contabilizados"
/// (catálogo BI, carpeta /Custom/Reportes), ejecutado remotamente mediante el servicio SOAP público
/// <c>ExternalReportWSSService</c> (operación <c>runReport</c>), con autenticación HTTP Basic
/// (usuario/contraseña de integración de ERP, configurados vía <c>dotnet user-secrets</c>).
///
/// El reporte SOLO soporta salida HTML o RTF (CSV/XML/Excel no están habilitados en su plantilla,
/// verificado empíricamente); se usa HTML por ser el más liviano/rápido de generar y parsear.
///
/// Parámetros reales del reporte (nombres técnicos verificados en el diseñador de layout de BI
/// Publisher, incluyen espacios tal cual): "Dependencia" (nombre de organización ERP), "Tipo_Doc"
/// (multi-selección: facturas/notas de crédito fiscales y no fiscales), "Origen" (fijo,
/// "Integracion_Origen" para el legado LEGACY_SYS), "Fecha Inicio", "Fecha Fin".
///
/// Igual que STG/Legado: expone <see cref="SearchAsync"/> para traer TODO un rango en una sola
/// llamada remota (evita el patrón N+1 de invocar el reporte una vez por factura), con caché de
/// corta duración (ver <see cref="CacheDuration"/>).
/// </remarks>
public sealed class CloudErpReportRepository : IErpInvoiceRepository
{
    private string SoapNamespace => _options.SoapNamespace;
    private const string XhtmlNamespace = "http://www.w3.org/1999/xhtml";

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private readonly HttpClient _httpClient;
    private readonly ErpOptions _options;
    private readonly IMemoryCache _cache;

    public CloudErpReportRepository(HttpClient httpClient, IOptions<ErpOptions> options, IMemoryCache cache)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _cache = cache;

        _httpClient.Timeout = TimeSpan.FromSeconds(_options.HttpTimeoutSeconds);
        var basicAuth = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.Username}:{_options.Password}"));
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basicAuth);
    }

    /// <summary>
    /// Índices de lo ya consultado en búsquedas por rango: documento -> factura ERP, y qué días de
    /// cada organización ya se consultaron. Permiten que el detalle de una factura de la búsqueda no
    /// vuelva a ejecutar el reporte BI día por día.
    /// </summary>
    private static readonly TimeSpan DocumentIndexDuration = TimeSpan.FromMinutes(30);

    private static string DocumentIndexKey(string erpOrganizationName, string documentNumber) =>
        $"erp-doc:{erpOrganizationName.Trim().ToUpperInvariant()}:{documentNumber.Trim().ToUpperInvariant()}";

    private static string CoveredDayKey(string erpOrganizationName, DateOnly day) =>
        $"erp-day:{erpOrganizationName.Trim().ToUpperInvariant()}:{day:yyyyMMdd}";

    private void IndexResults(string erpOrganizationName, DateOnly dateFrom, DateOnly dateTo, IEnumerable<ErpInvoice> results)
    {
        foreach (var invoice in results)
        {
            _cache.Set(DocumentIndexKey(erpOrganizationName, invoice.DocumentNumber), invoice, DocumentIndexDuration);
        }

        for (var day = dateFrom; day <= dateTo; day = day.AddDays(1))
        {
            _cache.Set(CoveredDayKey(erpOrganizationName, day), true, DocumentIndexDuration);
        }
    }

    public async Task<ErpInvoice?> GetAsync(string documentNumber, string erpOrganizationName, DateOnly? transactionDateHint = null, CancellationToken cancellationToken = default)
    {
        // Ya traída por una búsqueda reciente.
        if (_cache.TryGetValue(DocumentIndexKey(erpOrganizationName, documentNumber), out ErpInvoice? indexed) && indexed is not null)
        {
            return indexed;
        }

        if (transactionDateHint is { } hint)
        {
            // La búsqueda ya consultó ese día y no la encontró: mismo resultado que mostró la grilla.
            if (_cache.TryGetValue(CoveredDayKey(erpOrganizationName, hint), out bool covered) && covered)
            {
                return null;
            }

            // Ventana corta desde la fecha de la factura, en vez de recorrer todo el año.
            var windowResults = await SearchAsync(hint, hint.AddDays(_options.HintWindowDays), erpOrganizationName, cancellationToken);
            return windowResults.FirstOrDefault(i => string.Equals(i.DocumentNumber, documentNumber, StringComparison.OrdinalIgnoreCase));
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var dateFrom = hoy.AddDays(-_options.DefaultLookbackDays);

        var invoices = await SearchAsync(dateFrom, hoy, erpOrganizationName, cancellationToken);

        return invoices.FirstOrDefault(i => string.Equals(i.DocumentNumber, documentNumber, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<IReadOnlyList<ErpInvoice>> SearchAsync(DateOnly dateFrom, DateOnly dateTo, string erpOrganizationName, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"erp-search:{erpOrganizationName}:{dateFrom:yyyyMMdd}:{dateTo:yyyyMMdd}";
        if (_cache.TryGetValue(cacheKey, out List<ErpInvoice>? cached) && cached is not null)
        {
            return cached;
        }

        // Para rangos grandes (más de 1 día), dividir en chunks para paralelizar
        var daysDiff = (dateTo.DayNumber - dateFrom.DayNumber);
        if (daysDiff > 1)
        {
            return await SearchWithChunksAsync(dateFrom, dateTo, erpOrganizationName, cacheKey, cancellationToken);
        }

        // Para 1 día o menos, ejecutar directamente
        var reportBytes = await RunReportAsync(erpOrganizationName, dateFrom, dateTo, cancellationToken);
        var html = Encoding.UTF8.GetString(reportBytes);
        var results = ParseHtmlTable(html);

        _cache.Set(cacheKey, results, CacheDuration);
        IndexResults(erpOrganizationName, dateFrom, dateTo, results);

        return results;
    }

    private async Task<IReadOnlyList<ErpInvoice>> SearchWithChunksAsync(
        DateOnly dateFrom, 
        DateOnly dateTo,
        string erpOrganizationName,
        string parentCacheKey,
        CancellationToken cancellationToken)
    {
        const int chunkSizeDays = 1;
        const int maxConcurrentChunks = 3;

        var chunks = new List<(DateOnly From, DateOnly To)>();
        var currentDate = dateFrom;

        // Dividir en chunks de 1 día
        while (currentDate < dateTo)
        {
            var chunkEnd = currentDate.AddDays(chunkSizeDays);
            if (chunkEnd > dateTo)
            {
                chunkEnd = dateTo;
            }

            chunks.Add((currentDate, chunkEnd));
            currentDate = chunkEnd;
        }

        var results = new List<ErpInvoice>();

        // Ejecutar en paralelo con límite de concurrencia
        using (var semaphore = new System.Threading.SemaphoreSlim(maxConcurrentChunks))
        {
            var tasks = chunks.Select(async chunk =>
            {
                await semaphore.WaitAsync(cancellationToken);
                try
                {
                    var chunkBytes = await RunReportAsync(erpOrganizationName, chunk.From, chunk.To, cancellationToken);
                    var chunkHtml = Encoding.UTF8.GetString(chunkBytes);
                    return ParseHtmlTable(chunkHtml);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            var allResults = await Task.WhenAll(tasks);
            
            // Combinar resultados y eliminar duplicados
            foreach (var chunkResults in allResults)
            {
                results.AddRange(chunkResults);
            }
        }

        // Eliminar duplicados por DocumentNumber
        var uniqueResults = results
            .DistinctBy(r => r.DocumentNumber)
            .ToList();

        _cache.Set(parentCacheKey, uniqueResults, CacheDuration);
        IndexResults(erpOrganizationName, dateFrom, dateTo, uniqueResults);

        return uniqueResults;
    }

    private async Task<byte[]> RunReportAsync(string dependencia, DateOnly fechaInicio, DateOnly fechaFin, CancellationToken cancellationToken)
    {
        var reportPath = _options.ReportAbsolutePath.EndsWith(".xdo", StringComparison.OrdinalIgnoreCase)
            ? _options.ReportAbsolutePath
            : _options.ReportAbsolutePath + ".xdo";

        var soapBody = BuildRunReportEnvelope(reportPath, dependencia, fechaInicio, fechaFin);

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
            throw new InvalidOperationException($"Error al ejecutar el reporte BI '{reportPath}': {ExtractSoapFaultMessage(responseBody)}");
        }

        return ExtractReportBytes(responseBody);
    }

    private string BuildRunReportEnvelope(string reportPath, string dependencia, DateOnly fechaInicio, DateOnly fechaFin)
    {
        var parameters = new List<(string Name, string[] Values)>
        {
            ("Dependencia", [dependencia]),
            ("Tipo_Doc", _options.TipoDocValues),
            ("Origen", [_options.OrigenValue]),
            ("P_FECHAI", [fechaInicio.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture)]),
            ("P_FECHAF", [fechaFin.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture)])
        };

        var sb = new StringBuilder();
        foreach (var (name, values) in parameters)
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
    /// Parsea la tabla XHTML devuelta por BI Publisher: primera fila = encabezados (nombres de
    /// columna del Data Model, p. ej. ORGANIZACION/ORIGEN/TIPO_DOC/...), filas siguientes = datos.
    /// Se descarta cualquier fila sin "DOCUMENTO" (p. ej. la fila de totales al final de la tabla).
    ///
    /// Nota: BI Publisher genera XHTML con estilos en-line y encabezados dentro de &lt;span&gt;.
    /// Se extrae el contenido de texto puro y se normaliza. También contiene entidades HTML
    /// como &nbsp; que deben ser reemplazadas antes del parseo XML.
    /// </summary>
    private static List<ErpInvoice> ParseHtmlTable(string html)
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

        // Extraer encabezados (normalizar: mayúsculas, eliminar espacios extras).
        var headerCells = ExtractRowCells(rows[0], Xhtml).ToList();
        var columnIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headerCells.Count; i++)
        {
            var normalized = NormalizeColumnName(headerCells[i]);
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                columnIndex[normalized] = i;
            }
        }

        if (columnIndex.Count == 0)
        {
            return [];
        }

        var results = new List<ErpInvoice>();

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

            // Intenta "DOCUMENTO" primero, luego "DOCUMENT" (variante BI Publisher).
            var documento = Get("DOCUMENTO");
            if (string.IsNullOrWhiteSpace(documento))
            {
                documento = Get("DOCUMENT");
            }

            if (string.IsNullOrWhiteSpace(documento))
            {
                // Fila de totales/subtotales u otra fila sin documento: se descarta.
                continue;
            }

            results.Add(new ErpInvoice
            {
                Organization = Get("ORGANIZACION"),
                Origin = Get("ORIGEN"),
                DocumentType = Get("TIPO_DOC"),
                TransactionDate = ParseDate(Get("FECHA_TRX")),
                DocumentNumber = documento.Trim(),
                ErpTransactionNumber = Get("TRX_NUMBER"),
                CustomerName = Get("CLIENTE"),
                BeneficiaryName = Get("BENEFICIARIO"),
                Subtotal = ParseMoney(Get("SUBTOTAL")),
                Tax = ParseMoney(Get("IMPUESTO")),
                Discount1 = ParseMoney(Get("DESC1")),
                Discount2 = ParseMoney(Get("DESC2")),
                Total = ParseMoney(Get("TOTAL")),
                AccountingDate = ParseDate(Get("FECHA_CONTABLE"))
            });
        }

        return results;
    }

    /// <summary>
    /// Extrae el contenido de texto de cada celda (&lt;td&gt;) en una fila,
    /// incluyendo espacios dentro de &lt;span&gt; y otros elementos anidados.
    /// </summary>
    private static IEnumerable<string> ExtractRowCells(XElement row, Func<string, XName> Xhtml)
    {
        var cellElements = row.Elements(Xhtml("td")).Concat(row.Elements(Xhtml("th"))).ToList();
        foreach (var cell in cellElements)
        {
            // Extrae todo el contenido de texto anidado (incluye spans).
            var text = string.Concat(cell.DescendantNodes().OfType<XText>().Select(t => t.Value));
            yield return text.Trim();
        }
    }

    /// <summary>
    /// Normaliza el nombre de una columna: mayúsculas, elimina espacios, compara contra diccionario.
    /// </summary>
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

        // Intenta formato adicional: dd-MMM-yy (p. ej. "09-Sep-26").
        if (DateOnly.TryParseExact(value, "dd-MMM-yy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateAlt))
        {
            return dateAlt;
        }

        return default;
    }

    private static decimal ParseMoney(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0m;
        }

        // Elimina símbolo $, espacios, y comas de separador de miles.
        var cleaned = System.Text.RegularExpressions.Regex.Replace(value, @"[$\s,]", string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return 0m;
        }

        return decimal.TryParse(cleaned, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var amount)
            ? amount
            : 0m;
    }
}
