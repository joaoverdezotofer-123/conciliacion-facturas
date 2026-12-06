using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Infrastructure.Persistence.MockData;

/// <summary>
/// Datos de ejemplo en memoria (Fase 1.1) que representan el modelo LEGADO -&gt; STG -&gt; ERP -&gt; BI
/// para el módulo de Facturas, cubriendo los 8 escenarios de trazabilidad/conciliación descritos en
/// la tesis. LEGACY_A tiene tres unidades de negocio (BU_A, BU_B, BU_C) con más de 50 facturas
/// distribuidas entre ellas; LEGACY_B/BU_D se agrega adicionalmente para demostrar que el combo de
/// unidad de negocio realmente se filtra en cascada según el sistema legado seleccionado.
/// No se utilizan nombres reales de sistemas, tal como exige el alcance académico.
/// </summary>
public static class MockDataSeed
{
    public const string LegacyA = "LEGACY_A";
    public const string LegacyB = "LEGACY_B";

    public const string BuA = "BU_A";
    public const string BuB = "BU_B";
    public const string BuC = "BU_C";
    public const string BuD = "BU_D";

    /// <summary>Número de documento utilizado en el escenario 8 (mismo documento en dos unidades de negocio distintas).</summary>
    public const string SharedDocumentNumber = "007-900-000268900";

    public static readonly IReadOnlyList<LegacySystem> LegacySystems =
    [
        new() { Id = 1, Code = LegacyA, DisplayName = "Sistema Legado A", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
        new() { Id = 2, Code = LegacyB, DisplayName = "Sistema Legado B", IsActive = true, CreatedAt = DateTimeOffset.UtcNow }
    ];

    public static readonly IReadOnlyList<BusinessUnit> BusinessUnits =
    [
        new() { Id = 1, LegacySystemId = 1, Code = BuA, DisplayName = "Unidad de Negocio A", ErpOrganizationName = "Organización ERP A", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
        new() { Id = 2, LegacySystemId = 1, Code = BuB, DisplayName = "Unidad de Negocio B", ErpOrganizationName = "Organización ERP B", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
        new() { Id = 3, LegacySystemId = 1, Code = BuC, DisplayName = "Unidad de Negocio C", ErpOrganizationName = "Organización ERP C", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
        new() { Id = 4, LegacySystemId = 2, Code = BuD, DisplayName = "Unidad de Negocio D", ErpOrganizationName = "Organización ERP D", IsActive = true, CreatedAt = DateTimeOffset.UtcNow }
    ];

    /// <summary>Tipo de documento en el legado: "FACT" = factura fiscal (autorizada, con crédito tributario); "NV" = factura no fiscal (comprobante interno / nota de venta).</summary>
    public const string DocTypeFiscal = "FACT";
    public const string DocTypeNoFiscal = "NV";

    /// <summary>Equivalencias de tipo de documento por sistema legado, usadas por la conciliación Legado vs ERP (campo "Tipo").</summary>
    public static readonly IReadOnlyList<DocumentTypeMapping> DocumentTypeMappings =
    [
        new() { Id = 1, LegacySystemId = 1, LegacyValue = DocTypeFiscal, ErpValue = "FISCAL_INVOICE", IsActive = true },
        new() { Id = 2, LegacySystemId = 1, LegacyValue = DocTypeNoFiscal, ErpValue = "NON_FISCAL_INVOICE", IsActive = true }
    ];

    /// <summary>Traduce un tipo de documento del legado a su equivalente ERP para un sistema legado específico (solo para construir los mocks; en tiempo de ejecución esto lo resuelve <c>IDocumentTypeMappingRepository</c>).</summary>
    private static string MapErpDocumentType(string legacyCode, string legacyValue)
    {
        var legacySystemId = LegacySystems.FirstOrDefault(l => string.Equals(l.Code, legacyCode, StringComparison.OrdinalIgnoreCase))?.Id;

        return DocumentTypeMappings
            .FirstOrDefault(m => m.LegacySystemId == legacySystemId && m.IsActive &&
                                  string.Equals(m.LegacyValue, legacyValue, StringComparison.OrdinalIgnoreCase))
            ?.ErpValue ?? legacyValue;
    }

    public static readonly IReadOnlyList<DiagnosticRule> DiagnosticRules =
    [
        new()
        {
            Id = 1, Pattern = "customer account site", Category = "CUSTOMER_CONFIGURATION",
            Description = "El error indica que la factura no puede procesarse porque falta la configuración del sitio del cliente en ERP.",
            ProbableCause = "El cliente podría no disponer de un Customer Site válido para la unidad de negocio.",
            RecommendedAction = "Validar la configuración del sitio del cliente en ERP antes de reprocesar.",
            Severity = ErrorSeverity.High, AllowsReprocessing = true, IsActive = true
        },
        new()
        {
            Id = 2, Pattern = "already exists", Category = "DUPLICATE",
            Description = "La factura ya fue creada previamente en ERP en la nube.",
            ProbableCause = "Reintento automático de una factura que ya se procesó exitosamente.",
            RecommendedAction = "Verificar si la factura ya existe en ERP antes de reprocesar.",
            Severity = ErrorSeverity.Medium, AllowsReprocessing = false, IsActive = false
        },
        new()
        {
            Id = 3, Pattern = "document type", Category = "DOCUMENT_CONFIGURATION",
            Description = "El tipo de documento recibido desde el legado no está mapeado en ERP para esa unidad de negocio.",
            ProbableCause = "Falta parametrización de DocumentTypeMapping para el legado y tipo de documento indicados.",
            RecommendedAction = "Revisar el mapeo de tipos de documento (DocumentTypeMapping) para la unidad de negocio en ERP.",
            Severity = ErrorSeverity.Medium, AllowsReprocessing = true, IsActive = true
        }
    ];

    private static readonly DateOnly BaseDate = new(2026, 9, 1);

    public static readonly IReadOnlyList<LegacyInvoice> LegacyInvoices = BuildLegacyInvoices();
    public static readonly IReadOnlyList<StgInvoice> StgInvoices = BuildStgInvoices();
    public static readonly IReadOnlyList<ErpInvoice> ErpInvoices = BuildErpInvoices();
    public static readonly IReadOnlyList<ErpInvoiceError> ErpInvoiceErrors = BuildErpInvoiceErrors();

    private static LegacyInvoice CreateInvoice(string legacyCode, string businessUnitCode, string businessUnitName,
        string documentNumber, decimal amount, DateOnly date, string customerId, string customerName, string type = DocTypeFiscal)
    {
        var tax = Math.Round(amount * 0.12m, 2);
        return new LegacyInvoice
        {
            LegacyCode = legacyCode,
            BusinessUnitCode = businessUnitCode,
            BusinessUnitName = businessUnitName,
            DocumentNumber = documentNumber,
            TransactionType = type,
            CustomerIdentification = customerId,
            CustomerName = customerName,
            TransactionDate = date,
            AccountingDate = date,
            Currency = "USD",
            Subtotal = amount,
            Tax = tax,
            Discount = 0m,
            TotalAmount = amount + tax
        };
    }

    private static IReadOnlyList<LegacyInvoice> BuildLegacyInvoices()
    {
        var invoices = new List<LegacyInvoice>
        {
            // ===== BU_A: escenarios 1, 2, 7 y 8 (documento compartido) =====
            CreateInvoice(LegacyA, BuA, "Unidad de Negocio A", "007-900-000268801", 1000.00m, BaseDate, "0900000001", "Cliente Demo A1"), // Reconciled
            CreateInvoice(LegacyA, BuA, "Unidad de Negocio A", "007-900-000268802", 1500.00m, BaseDate.AddDays(1), "0900000002", "Cliente Demo A2"), // Inconsistent
            CreateInvoice(LegacyA, BuA, "Unidad de Negocio A", "007-900-000268803", 800.00m, BaseDate.AddDays(2), "0900000003", "Cliente Demo A3"), // Error histórico -> ahora conciliada
            CreateInvoice(LegacyA, BuA, "Unidad de Negocio A", SharedDocumentNumber, 500.00m, BaseDate.AddDays(3), "0900000004", "Cliente Demo A4"), // Reconciled (comparte número con BU_B)

            // ===== BU_B: escenarios 3, 4, 6 y 8 (mismo documento, contexto distinto) =====
            CreateInvoice(LegacyA, BuB, "Unidad de Negocio B", "007-900-000268851", 1200.00m, BaseDate, "0900000101", "Cliente Demo B1"), // Error BI reprocesable
            CreateInvoice(LegacyA, BuB, "Unidad de Negocio B", "007-900-000268852", 950.00m, BaseDate.AddDays(1), "0900000102", "Cliente Demo B2"), // N/D reprocesable
            CreateInvoice(LegacyA, BuB, "Unidad de Negocio B", "007-900-000268853", 1330.00m, BaseDate.AddDays(2), "0900000103", "Cliente Demo B3"), // Duplicada, no reprocesable
            CreateInvoice(LegacyA, BuB, "Unidad de Negocio B", SharedDocumentNumber, 500.00m, BaseDate.AddDays(3), "0900000104", "Cliente Demo B4"), // No extraída (mismo doc que BU_A, distinto resultado)

            // ===== BU_C: escenario 5 (no extraída) y una conciliada =====
            CreateInvoice(LegacyA, BuC, "Unidad de Negocio C", "007-900-000268870", 700.00m, BaseDate, "0900000201", "Cliente Demo C1"), // No extraída
            CreateInvoice(LegacyA, BuC, "Unidad de Negocio C", "007-900-000268871", 900.00m, BaseDate.AddDays(1), "0900000202", "Cliente Demo C2", DocTypeNoFiscal) // Reconciled (factura NO fiscal)
        };

        // Rellenar cada unidad de negocio con facturas adicionales "Reconciliadas" hasta superar las 50
        // facturas mínimas exigidas para LEGACY_A, distribuidas entre BU_A, BU_B y BU_C.
        AddFillerInvoices(invoices, LegacyA, BuA, "Unidad de Negocio A", "007-900-000268", 910, 16, "0900000A", "Cliente Relleno A");
        AddFillerInvoices(invoices, LegacyA, BuB, "Unidad de Negocio B", "007-900-000268", 950, 14, "0900000B", "Cliente Relleno B");
        AddFillerInvoices(invoices, LegacyA, BuC, "Unidad de Negocio C", "007-900-000268", 990, 13, "0900000C", "Cliente Relleno C");

        // LEGACY_B / BU_D: conjunto reducido, únicamente para demostrar el filtrado en cascada por sistema legado.
        AddFillerInvoices(invoices, LegacyB, BuD, "Unidad de Negocio D", "004-500-000114", 500, 5, "0400000D", "Cliente Demo D");

        return invoices;
    }

    private static void AddFillerInvoices(List<LegacyInvoice> invoices, string legacyCode, string businessUnitCode,
        string businessUnitName, string documentPrefix, int documentStart, int count, string customerPrefix, string customerNamePrefix)
    {
        for (var i = 0; i < count; i++)
        {
            var documentNumber = $"{documentPrefix}{documentStart + i}";
            var customerId = $"{customerPrefix}{i:00}";
            // Alterna factura fiscal / no fiscal para demostrar que ambos tipos participan del universo
            // y se concilian correctamente contra ERP mediante DocumentTypeMapping.
            var type = i % 3 == 0 ? DocTypeNoFiscal : DocTypeFiscal;
            invoices.Add(CreateInvoice(legacyCode, businessUnitCode, businessUnitName, documentNumber,
                600.00m + i * 25, BaseDate.AddDays(i % 2), customerId, $"{customerNamePrefix} {i + 1}", type));
        }
    }

    private static IReadOnlyList<StgInvoice> BuildStgInvoices()
    {
        var stgInvoices = new List<StgInvoice>();
        var stgId = 1;

        // Escenarios con STG explícito.
        AddStg("007-900-000268801", BuA); // Reconciled
        AddStg("007-900-000268802", BuA); // Inconsistent
        AddStg("007-900-000268803", BuA); // Error histórico -> ahora conciliada
        AddStg(SharedDocumentNumber, BuA); // Reconciled (BU_A)
        AddStg("007-900-000268851", BuB); // Error BI reprocesable
        AddStg("007-900-000268852", BuB); // N/D reprocesable
        AddStg("007-900-000268853", BuB); // Duplicada, no reprocesable
        // SharedDocumentNumber en BU_B NO se extrae a STG (escenario "No extraída").
        // "007-900-000268870" en BU_C NO se extrae a STG (escenario "No extraída").
        AddStg("007-900-000268871", BuC); // Reconciled

        foreach (var invoice in LegacyInvoices)
        {
            var isScenarioInvoice = invoice.DocumentNumber is
                "007-900-000268801" or "007-900-000268802" or "007-900-000268803" or "007-900-000268851" or
                "007-900-000268852" or "007-900-000268853" or "007-900-000268870" or "007-900-000268871";

            var isSharedInBuA = invoice.DocumentNumber == SharedDocumentNumber && invoice.BusinessUnitCode == BuA;

            if (isScenarioInvoice || isSharedInBuA)
            {
                continue; // ya agregado explícitamente arriba.
            }

            if (invoice.DocumentNumber == SharedDocumentNumber && invoice.BusinessUnitCode == BuB)
            {
                continue; // escenario "No extraída": no debe existir en STG.
            }

            // Todas las facturas de relleno se consideran extraídas correctamente a STG.
            AddStg(invoice.DocumentNumber, invoice.BusinessUnitCode, invoice.LegacyCode, invoice.TransactionDate, invoice.TotalAmount, invoice.CustomerIdentification);
        }

        return stgInvoices;

        void AddStg(string documentNumber, string businessUnitCode, string legacyCode = LegacyA, DateOnly? loadDate = null,
            decimal? totalAmount = null, string? customerId = null)
        {
            var legacy = LegacyInvoices.First(i => i.LegacyCode == legacyCode && i.BusinessUnitCode == businessUnitCode && i.DocumentNumber == documentNumber);

            stgInvoices.Add(new StgInvoice
            {
                Id = $"STG-{stgId++}",
                LegacyCode = legacyCode,
                BusinessUnitCode = businessUnitCode,
                DocumentNumber = documentNumber,
                IntegrationOrigin = "AR_INVOICE",
                CustomerIdentification = customerId ?? legacy.CustomerIdentification,
                TransactionDate = loadDate ?? legacy.TransactionDate,
                TotalAmount = totalAmount ?? legacy.TotalAmount,
                TransactionType = legacy.TransactionType,
                StgStatusRaw = "P",
                LoadDate = legacy.TransactionDate,
                ProcessDate = legacy.TransactionDate.AddDays(1)
            });
        }
    }

    private static IReadOnlyList<ErpInvoice> BuildErpInvoices()
    {
        var erpInvoices = new List<ErpInvoice>();

        void AddErp(string documentNumber, string businessUnitCode, decimal? totalOverride = null, string legacyCode = LegacyA)
        {
            var legacy = LegacyInvoices.First(i => i.LegacyCode == legacyCode && i.BusinessUnitCode == businessUnitCode && i.DocumentNumber == documentNumber);
            var organization = BusinessUnits.First(bu => bu.LegacySystemId == LegacySystems.First(l => l.Code == legacyCode).Id && bu.Code == businessUnitCode).ErpOrganizationName;

            erpInvoices.Add(new ErpInvoice
            {
                Organization = organization,
                Origin = "AR_INTERFACE",
                DocumentType = MapErpDocumentType(legacyCode, legacy.TransactionType),
                TransactionDate = legacy.TransactionDate,
                DocumentNumber = documentNumber,
                ErpTransactionNumber = $"ERP-{documentNumber}",
                CustomerName = legacy.CustomerName,
                BeneficiaryName = legacy.CustomerName,
                Subtotal = legacy.Subtotal,
                Tax = legacy.Tax,
                Discount1 = 0m,
                Discount2 = 0m,
                Total = totalOverride ?? legacy.TotalAmount,
                AccountingDate = legacy.AccountingDate
            });
        }

        // Escenario 1: reconciliada.
        AddErp("007-900-000268801", BuA);
        // Escenario 2: inconsistente (monto distinto al legado).
        AddErp("007-900-000268802", BuA, totalOverride: 1000.00m);
        // Escenario 7: error histórico, pero ERP existe actualmente -> conciliada (evidencia final tiene prioridad).
        AddErp("007-900-000268803", BuA);
        // Escenario 8 (BU_A): reconciliada.
        AddErp(SharedDocumentNumber, BuA);
        // Escenario 8 (BU_B): NO existe en ERP (no extraída).
        // Escenarios 3/4/6 (BU_B): ninguno existe en ERP.
        // Escenario 5 (BU_C, no extraída): no existe en ERP.
        // Reconciliada de BU_C.
        AddErp("007-900-000268871", BuC);

        var scenarioDocs = new HashSet<(string LegacyCode, string BusinessUnitCode, string DocumentNumber)>
        {
            (LegacyA, BuA, "007-900-000268801"), (LegacyA, BuA, "007-900-000268802"), (LegacyA, BuA, "007-900-000268803"),
            (LegacyA, BuA, SharedDocumentNumber), (LegacyA, BuB, "007-900-000268851"), (LegacyA, BuB, "007-900-000268852"),
            (LegacyA, BuB, "007-900-000268853"), (LegacyA, BuB, SharedDocumentNumber), (LegacyA, BuC, "007-900-000268870"),
            (LegacyA, BuC, "007-900-000268871")
        };

        foreach (var invoice in LegacyInvoices)
        {
            if (scenarioDocs.Contains((invoice.LegacyCode, invoice.BusinessUnitCode, invoice.DocumentNumber)))
            {
                continue; // ya agregado explícitamente arriba (o intencionalmente excluido).
            }

            // Todas las facturas de relleno están conciliadas: existen en ERP con el mismo monto.
            AddErp(invoice.DocumentNumber, invoice.BusinessUnitCode, legacyCode: invoice.LegacyCode);
        }

        return erpInvoices;
    }

    private static IReadOnlyList<ErpInvoiceError> BuildErpInvoiceErrors()
    {
        var legacyB1 = LegacyInvoices.First(i => i.DocumentNumber == "007-900-000268851" && i.BusinessUnitCode == BuB);
        var legacyB3 = LegacyInvoices.First(i => i.DocumentNumber == "007-900-000268853" && i.BusinessUnitCode == BuB);
        var legacyA3 = LegacyInvoices.First(i => i.DocumentNumber == "007-900-000268803" && i.BusinessUnitCode == BuA);

        return
        [
            // Escenario 3: error BI reprocesable (no es duplicado; la regla "customer account site" permite reprocesar).
            new ErpInvoiceError
            {
                BusinessUnitCode = BuB,
                DocumentNumber = legacyB1.DocumentNumber,
                InvoiceDate = legacyB1.TransactionDate,
                LegacyCode = LegacyA,
                TransactionType = legacyB1.TransactionType,
                CustomerName = legacyB1.CustomerName,
                CustomerIdentification = legacyB1.CustomerIdentification,
                Status = "ERROR",
                OriginalErrorMessage = "ORA-20001: Customer account site not found for business unit BU_B.",
                LastUpdateDate = new DateTimeOffset(legacyB1.TransactionDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            },
            // Escenario 6: error de duplicidad, NO reprocesable.
            new ErpInvoiceError
            {
                BusinessUnitCode = BuB,
                DocumentNumber = legacyB3.DocumentNumber,
                InvoiceDate = legacyB3.TransactionDate,
                LegacyCode = LegacyA,
                TransactionType = legacyB3.TransactionType,
                CustomerName = legacyB3.CustomerName,
                CustomerIdentification = legacyB3.CustomerIdentification,
                Status = "ERROR",
                OriginalErrorMessage = "ORA-20050: Document already exists in target system.",
                LastUpdateDate = new DateTimeOffset(legacyB3.TransactionDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            },
            // Escenario 7: error histórico (anterior a que ERP finalmente recibiera el documento). El estado actual
            // debe ser CONCILIADA porque ERP tiene evidencia final más reciente (ver InvoiceStatusCalculator caso 5).
            new ErpInvoiceError
            {
                BusinessUnitCode = BuA,
                DocumentNumber = legacyA3.DocumentNumber,
                InvoiceDate = legacyA3.TransactionDate,
                LegacyCode = LegacyA,
                TransactionType = legacyA3.TransactionType,
                CustomerName = legacyA3.CustomerName,
                CustomerIdentification = legacyA3.CustomerIdentification,
                Status = "ERROR",
                OriginalErrorMessage = "ORA-20001: Customer account site not found for business unit BU_A.",
                LastUpdateDate = new DateTimeOffset(legacyA3.TransactionDate.ToDateTime(new TimeOnly(2, 0)), TimeSpan.Zero),
                ErpTransactionNumber = $"ERP-{legacyA3.DocumentNumber}",
                ErpTransactionDate = legacyA3.TransactionDate
            }
        ];
    }
}
