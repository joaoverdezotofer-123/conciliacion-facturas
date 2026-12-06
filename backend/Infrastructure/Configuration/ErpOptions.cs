namespace tesis.Backend.Infrastructure.Configuration;

/// <summary>
/// Opciones de configuración del canal de integración con ERP en la nube (Fase 2), enlazadas
/// desde appsettings.json (sección "Erp"). La fuente real es el reporte reporte BI
/// "RP_Documentos_Contabilizados" (carpeta /Custom/Reportes del catálogo BI), ejecutado
/// remotamente mediante el servicio SOAP público <c>ExternalReportWSSService</c>. Usuario y
/// contraseña de ERP (usuario/rol de integración) se configuran vía
/// <c>dotnet user-secrets</c> (Erp:Username / Erp:Password), NUNCA en este archivo ni en el repo.
/// </summary>
public sealed class ErpOptions
{
    public const string SectionName = "Erp";

    /// <summary>
    /// Interruptor Mock↔Real: en <c>false</c> usa <see cref="tesis.Backend.Infrastructure.CloudErp.MockErpInvoiceRepository"/>
    /// (datos simulados en memoria); en <c>true</c> usa <see cref="tesis.Backend.Infrastructure.CloudErp.CloudErpReportRepository"/>
    /// contra el reporte BI real.
    /// </summary>
    public bool UseRealSource { get; set; }

    /// <summary>URL base del ambiente de ERP en la nube (p. ej. https://erp.ejemplo.com).</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Usuario de integración de ERP. Configurar vía user-secrets, no aquí.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Contraseña del usuario de integración. Configurar vía user-secrets, no aquí.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Ruta absoluta del reporte en el catálogo BI (sin extensión .xdo en el parámetro SOAP, pero
    /// se agrega automáticamente si falta).
    /// </summary>
    public string ReportAbsolutePath { get; set; } = "/Custom/Reportes/RP_Documentos_Contabilizados";

    /// <summary>
    /// Valores exactos del parámetro multi-selección "Tipo_Doc" del reporte que representan
    /// facturas y notas de crédito fiscales/no fiscales (único universo de interés de la Fase 2).
    /// </summary>
    public string[] TipoDocValues { get; set; } = ["Factura Fiscal", "Factura No Fiscal", "NC_Fiscal", "NC_No Fiscal"];

    /// <summary>Valor fijo del parámetro "Origen" del reporte para el legado LEGACY_SYS.</summary>
    /// <summary>Espacio de nombres SOAP del servicio de reportes (se define por configuración).</summary>
    public string SoapNamespace { get; set; } = string.Empty;

    public string OrigenValue { get; set; } = "Integracion_Origen";

    /// <summary>
    /// Formato de salida solicitado al reporte (parámetro <c>attributeFormat</c> del SOAP). Solo
    /// HTML y RTF están habilitados actualmente en la plantilla del reporte; HTML es el más rápido
    /// de generar/transmitir/parsear de los dos.
    /// </summary>
    public string OutputFormat { get; set; } = "html";

    /// <summary>
    /// Igual que <c>Stg:DefaultLookbackDays</c>: ventana usada por <see cref="Application.Interfaces.IErpInvoiceRepository.GetAsync"/>
    /// cuando se consulta un único documento sin conocer su fecha de transacción.
    /// </summary>
    public int DefaultLookbackDays { get; set; } = 365;

    /// <summary>
    /// Días posteriores a la fecha de la factura en el legado que se revisan en el ERP cuando se
    /// consulta un único documento con fecha conocida (el ERP puede registrarlo días después).
    /// </summary>
    public int HintWindowDays { get; set; } = 7;

    /// <summary>
    /// Timeout HTTP para la llamada SOAP (generar reportes BI puede ser lento, según volumen).
    /// </summary>
    public int HttpTimeoutSeconds { get; set; } = 180;

    /// <summary>
    /// Tamaño (en días) de cada bloque en que se divide una búsqueda de errores de integración por rango.
    /// El reporte BI de un mes completo supera <see cref="HttpTimeoutSeconds"/>; en bloques de este
    /// tamaño cada llamada responde a tiempo.
    /// </summary>
    public int ErrorsSearchChunkSizeDays { get; set; } = 7;

    /// <summary>
    /// Máximo de bloques del reporte de errores consultados a la vez. Se mantiene bajo para no
    /// sobrecargar ERP (la búsqueda de documentos del ERP corre en paralelo con esta).
    /// </summary>
    public int ErrorsMaxConcurrentChunks { get; set; } = 3;
}
