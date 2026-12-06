using System.Threading.RateLimiting;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tesis.Backend.Api.Middleware;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Services;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.Enums;
using tesis.Backend.Infrastructure.Authentication;
using tesis.Backend.Infrastructure.BackgroundJobs;
using tesis.Backend.Infrastructure.Configuration;
using tesis.Backend.Infrastructure.STG;
using tesis.Backend.Infrastructure.Export;
using tesis.Backend.Infrastructure.Legacy;
using tesis.Backend.Infrastructure.MachineLearning;
using tesis.Backend.Infrastructure.ErpErrors;
using tesis.Backend.Infrastructure.CloudErp;
using tesis.Backend.Infrastructure.Persistence;
using tesis.Backend.Infrastructure.Persistence.MockData;
using tesis.Backend.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

// Controladores REST + serialización de enums como texto (más legible en el frontend) + filtro global
// que exige cambio de contraseña antes de permitir el uso del resto de la API (Fase 1.2).
builder.Services.AddControllers(options => options.Filters.Add<MustChangePasswordFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Caché en memoria de corta duración para las consultas remotas al legado real (base remota vía
// OPENQUERY) y a STG: evita repetir la MISMA consulta lenta cuando el usuario busca y luego
// exporta (o vuelve a buscar) el mismo filtro (legado + unidad + rango de fechas) en pocos minutos.
builder.Services.AddMemoryCache();

// Swagger / OpenAPI.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "tesis.Backend API",
        Version = "v1",
        Description = "Plataforma web para trazabilidad, conciliación y diagnóstico automatizado de " +
                      "facturas de Cuentas por Cobrar entre sistemas legados y ERP en la nube."
    });
});

// CORS: habilita el frontend Angular configurado en appsettings (desarrollo: http://localhost:4200).
const string CorsPolicyName = "AllowFrontend";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicyName, policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

// Autenticación local por JWT con roles (Fase 1.2). Reemplaza a Microsoft Entra ID, evaluado y
// descartado explícitamente para el piloto.
builder.Services.AddLocalJwtAuthentication(builder.Configuration);

// Límite de tasa para el endpoint de login: mitiga fuerza bruta además del bloqueo por usuario.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("LoginPolicy", httpContext =>
    {
        var authOptions = httpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthOptions>>().Value;
        var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocido";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = authOptions.LoginRateLimitPermitLimit,
            Window = TimeSpan.FromSeconds(authOptions.LoginRateLimitWindowSeconds),
            QueueLimit = 0
        });
    });
});

// Persistencia propia del aplicativo (Fase 1.3): usuarios locales, bitácora de auditoría y catálogo
// de reglas de diagnóstico, en SQL Server (instancia local "localhost\SQLEXPRESS", base "ConciliacionFacturas").
// La información de sistemas legados, STG y ERP en la nube proviene de otras fuentes y NO se
// guarda aquí (sigue siendo Mock en memoria, ver más abajo).
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("AppDb")
        ?? @"Server=localhost\SQLEXPRESS;Database=ConciliacionFacturas;Trusted_Connection=True;TrustServerCertificate=True;"));

// Repositorios (Fase 1.1: implementaciones Mock; se reemplazan por fuentes reales en Fase 2).
// LegacySystems/BusinessUnits (Fase 2): catálogo paramétrico real, persistido en ConciliacionFacturas (ver
// tablas "LegacySystems"/"BusinessUnits" y siembra más abajo). Ya no son Mock.
builder.Services.AddScoped<ILegacySystemRepository, EfLegacySystemRepository>();
builder.Services.AddScoped<IBusinessUnitRepository, EfBusinessUnitRepository>();
builder.Services.AddScoped<IErrorCategoryAreaRepository, EfErrorCategoryAreaRepository>();
builder.Services.AddScoped<IErrorAreaDerivationRepository, EfErrorAreaDerivationRepository>();

// Legado (Fase 2, en construcción): interruptor Mock↔Real según "Legacy:UseRealSource". La
// implementación real ejecuta SP de solo lectura ya creados en STG (gateway hacia LEGACY_SYS vía
// Linked Server + OPENQUERY) con autenticación integrada de Windows (ver appsettings.json).
builder.Services.Configure<LegacyOptions>(builder.Configuration.GetSection(LegacyOptions.SectionName));
if (builder.Configuration.GetValue<bool>("Legacy:UseRealSource"))
{
    builder.Services.AddScoped<ILegacyInvoiceRepository, SqlServerLegacyInvoiceRepository>();
}
else
{
    builder.Services.AddSingleton<ILegacyInvoiceRepository, MockLegacyInvoiceRepository>();
}

// STG (Fase 2, en construcción): interruptor Mock↔Real según "Stg:UseRealSource". La implementación
// real ejecuta un SP de solo lectura ya creado en el SQL Server on-premise de STG con
// autenticación integrada de Windows (ver appsettings.json).
builder.Services.Configure<StgOptions>(builder.Configuration.GetSection(StgOptions.SectionName));
if (builder.Configuration.GetValue<bool>("Stg:UseRealSource"))
{
    builder.Services.AddScoped<IStgInvoiceRepository, SqlServerStgInvoiceRepository>();
}
else
{
    builder.Services.AddSingleton<IStgInvoiceRepository, MockStgInvoiceRepository>();
}

builder.Services.Configure<ErpOptions>(builder.Configuration.GetSection(ErpOptions.SectionName));
if (builder.Configuration.GetValue<bool>("Erp:UseRealSource"))
{
    builder.Services.AddHttpClient<IErpInvoiceRepository, CloudErpReportRepository>((sp, client) =>
    {
        var erpOptions = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ErpOptions>>().Value;
        client.BaseAddress = new Uri(erpOptions.BaseUrl);
    }).ConfigureHttpClient(client => 
    {
        client.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate");
    });
    
    // También registra el repositorio de errores desde ERP
    builder.Services.AddHttpClient<IErpInvoiceErrorRepository, CloudErpInvoiceErrorRepository>((sp, client) =>
    {
        var erpOptions = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ErpOptions>>().Value;
        client.BaseAddress = new Uri(erpOptions.BaseUrl);
    }).ConfigureHttpClient(client => 
    {
        client.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate");
    });
}
else
{
    builder.Services.AddSingleton<IErpInvoiceRepository, MockErpInvoiceRepository>();
    builder.Services.AddSingleton<IErpInvoiceErrorRepository, MockErpInvoiceErrorRepository>();
}
builder.Services.AddScoped<IDiagnosticRuleRepository, EfDiagnosticRuleRepository>();
builder.Services.AddScoped<IDocumentTypeMappingRepository, SqlServerDocumentTypeMappingRepository>();
builder.Services.AddScoped<IAuditRepository, EfAuditRepository>();

// Servicios de aplicación (casos de uso).
builder.Services.AddScoped<IInvoiceMatchingService, InvoiceMatchingService>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<IInvoiceTraceabilityService, InvoiceTraceabilityService>();
builder.Services.AddScoped<IReconciliationService, ReconciliationService>();
builder.Services.AddScoped<IErrorDiagnosticService, ErrorDiagnosticService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();

// Precalentamiento del dashboard en segundo plano (interruptor: Dashboard:BackgroundRefresh en appsettings.json).
builder.Services.Configure<DashboardOptions>(builder.Configuration.GetSection(DashboardOptions.SectionName));
if (builder.Configuration.GetValue("Dashboard:BackgroundRefresh", true))
{
    builder.Services.AddHostedService<DashboardWarmupService>();
}
builder.Services.AddScoped<IInvoiceExportService, InvoiceExportService>();

// Componente de Machine Learning / Clasificación Inteligente de Errores (Fase ML)
builder.Services.Configure<MachineLearningOptions>(builder.Configuration.GetSection(MachineLearningOptions.SectionName));
builder.Services.AddSingleton<IErrorTextNormalizer, ErrorTextNormalizer>();

if (builder.Configuration.GetValue<bool>("MachineLearning:Enabled"))
{
    builder.Services.AddSingleton<IIntelligentErrorClassifier, MlNetIntelligentErrorClassifier>();
}
else
{
    builder.Services.AddSingleton<IIntelligentErrorClassifier, DisabledIntelligentErrorClassifier>();
}

// Autenticación local y administración de usuarios (Fase 1.2).
builder.Services.AddScoped<IUserRepository, EfUserRepository>();
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddSingleton<IEmailCryptoService, AesGcmEmailCryptoService>();
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserAdminService, UserAdminService>();

var app = builder.Build();

app.UseAppExceptionHandling();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Crea la base de datos SQL Server del aplicativo si no existe (tablas Users, AuditLogEntries,
// DiagnosticRules) y siembra datos iniciales: el administrador inicial (bootstrap, sin autorregistro
// pública, debe existir al menos una cuenta Administrador) y el catálogo de reglas de diagnóstico.
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    dbContext.Database.EnsureCreated();

    var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
    if (await userRepository.CountAsync() == 0)
    {
        var authOptions = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthOptions>>().Value;
        var emailCrypto = scope.ServiceProvider.GetRequiredService<IEmailCryptoService>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var bootstrapEmail = emailCrypto.Normalize(
            app.Configuration["Auth:BootstrapAdminEmail"] ?? $"admin@{authOptions.AllowedEmailDomain}");
        var temporaryPassword = SecureTempPasswordGenerator.Generate(authOptions.TemporaryPasswordLength);

        var bootstrapAdmin = new AppUser
        {
            Id = Guid.NewGuid(),
            EmailEncrypted = emailCrypto.Encrypt(bootstrapEmail),
            EmailHash = emailCrypto.Hash(bootstrapEmail),
            PasswordHash = passwordHasher.Hash(temporaryPassword),
            Role = ApplicationRole.Administrador,
            MustChangePassword = true,
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        await userRepository.AddAsync(bootstrapAdmin);

        app.Logger.LogWarning(
            "==================== USUARIO ADMINISTRADOR INICIAL CREADO ====================\n" +
            "Correo: {Email}\nContraseña temporal (solo se muestra esta vez): {Password}\n" +
            "Debe cambiarla en el primer inicio de sesión.\n" +
            "================================================================================",
            bootstrapEmail, temporaryPassword);
    }

    if (!await dbContext.DiagnosticRules.AnyAsync())
    {
        dbContext.DiagnosticRules.AddRange(MockDataSeed.DiagnosticRules);
        await dbContext.SaveChangesAsync();
        app.Logger.LogInformation("Catálogo de reglas de diagnóstico sembrado ({Count} reglas).", MockDataSeed.DiagnosticRules.Count);
    }

    // Catálogo real de sistemas legados / unidades de negocio (Fase 2). "EnsureCreated()" NO agrega
    // tablas nuevas a una base de datos que ya existía (solo crea el esquema completo si la base es
    // nueva), por eso las tablas "LegacySystems"/"BusinessUnits" se crean aquí de forma idempotente
    // (IF NOT EXISTS) sin tocar las tablas ya existentes (Users, AuditLogEntries, DiagnosticRules).
    await dbContext.Database.ExecuteSqlRawAsync("""
        IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'LegacySystems')
        BEGIN
            CREATE TABLE [LegacySystems] (
                [Id] INT NOT NULL PRIMARY KEY,
                [Code] NVARCHAR(30) NOT NULL,
                [DisplayName] NVARCHAR(200) NOT NULL,
                [IsActive] BIT NOT NULL,
                [CreatedAt] DATETIMEOFFSET NOT NULL
            );
            CREATE UNIQUE INDEX [IX_LegacySystems_Code] ON [LegacySystems]([Code]);
        END
        """);

    await dbContext.Database.ExecuteSqlRawAsync("""
        IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'BusinessUnits')
        BEGIN
            CREATE TABLE [BusinessUnits] (
                [Id] INT NOT NULL PRIMARY KEY,
                [LegacySystemId] INT NOT NULL,
                [Code] NVARCHAR(10) NOT NULL,
                [DisplayName] NVARCHAR(200) NOT NULL,
                [ErpOrganizationName] NVARCHAR(200) NOT NULL,
                [IsActive] BIT NOT NULL,
                [CreatedAt] DATETIMEOFFSET NOT NULL,
                CONSTRAINT [FK_BusinessUnits_LegacySystems] FOREIGN KEY ([LegacySystemId]) REFERENCES [LegacySystems]([Id])
            );
            CREATE UNIQUE INDEX [IX_BusinessUnits_LegacySystemId_Code] ON [BusinessUnits]([LegacySystemId], [Code]);
        END
        """);

    if (!await dbContext.LegacySystems.AnyAsync())
    {
        var legacySystem = new LegacySystem { Id = 1, Code = "LEGACY_SYS", DisplayName = "Sistema Legado", IsActive = true, CreatedAt = DateTimeOffset.UtcNow };
        dbContext.LegacySystems.Add(legacySystem);
        await dbContext.SaveChangesAsync();

        // Unidades de negocio de ejemplo de LEGACY_SYS. ErpOrganizationName queda igual al nombre
        // hasta que se integre el mapeo real contra ERP en la nube (hoy Mock, Fase 2 pendiente).
        dbContext.BusinessUnits.AddRange(
            new BusinessUnit { Id = 1, LegacySystemId = legacySystem.Id, Code = "01", DisplayName = "UNIDAD DE NEGOCIO 01", ErpOrganizationName = "UNIDAD DE NEGOCIO 01", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
            new BusinessUnit { Id = 3, LegacySystemId = legacySystem.Id, Code = "03", DisplayName = "UNIDAD DE NEGOCIO 03", ErpOrganizationName = "UNIDAD DE NEGOCIO 03", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
            new BusinessUnit { Id = 4, LegacySystemId = legacySystem.Id, Code = "04", DisplayName = "UNIDAD DE NEGOCIO 04", ErpOrganizationName = "UNIDAD DE NEGOCIO 04", IsActive = true, CreatedAt = DateTimeOffset.UtcNow },
            new BusinessUnit { Id = 5, LegacySystemId = legacySystem.Id, Code = "12", DisplayName = "UNIDAD DE NEGOCIO 12", ErpOrganizationName = "UNIDAD DE NEGOCIO 12", IsActive = true, CreatedAt = DateTimeOffset.UtcNow });

        await dbContext.SaveChangesAsync();
        app.Logger.LogInformation("Catálogo real de sistemas legados/unidades de negocio sembrado (LEGACY_SYS + 5 unidades de negocio).");
    }

    // Tabla de Áreas de Atención Sugeridas por Categoría de Error (Fase ML / Diagnóstico Inteligente).
    await dbContext.Database.ExecuteSqlRawAsync("""
        IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ErrorCategoryAreas')
        BEGIN
            CREATE TABLE [ErrorCategoryAreas] (
                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [CategoryCode] NVARCHAR(100) NOT NULL,
                [AreaName] NVARCHAR(150) NOT NULL,
                [Description] NVARCHAR(500) NULL,
                [ResponsibleRole] NVARCHAR(100) NULL,
                [EscalationContact] NVARCHAR(150) NULL,
                [EstimatedResolutionTime] NVARCHAR(50) NULL,
                [IsActive] BIT NOT NULL DEFAULT 1,
                [CreatedAt] DATETIMEOFFSET NOT NULL DEFAULT SYSDATETIMEOFFSET(),
                [UpdatedAt] DATETIMEOFFSET NULL
            );
            CREATE UNIQUE INDEX [IX_ErrorCategoryAreas_CategoryCode] ON [ErrorCategoryAreas]([CategoryCode]);
        END
        """);

    // Decisiones humanas de derivación de área (confirmar/reasignar el área sugerida por el ML).
    await dbContext.Database.ExecuteSqlRawAsync("""
        IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ErrorAreaDerivations')
        BEGIN
            CREATE TABLE [ErrorAreaDerivations] (
                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [LegacySystemCode] NVARCHAR(50) NOT NULL,
                [BusinessUnitCode] NVARCHAR(10) NOT NULL,
                [DocumentNumber] NVARCHAR(100) NOT NULL,
                [PredictedCategory] NVARCHAR(100) NULL,
                [Confidence] FLOAT NULL,
                [ModelVersion] NVARCHAR(100) NULL,
                [SuggestedAreaName] NVARCHAR(150) NOT NULL,
                [FinalAreaName] NVARCHAR(150) NOT NULL,
                [WasAccepted] BIT NOT NULL,
                [Comment] NVARCHAR(500) NULL,
                [DecidedByUserId] UNIQUEIDENTIFIER NOT NULL,
                [DecidedByEmail] NVARCHAR(256) NOT NULL,
                [DecidedAtUtc] DATETIMEOFFSET NOT NULL
            );
            CREATE INDEX [IX_ErrorAreaDerivations_Invoice] ON [ErrorAreaDerivations]
                ([LegacySystemCode], [BusinessUnitCode], [DocumentNumber], [DecidedAtUtc]);
        END
        """);

    // Migración 2026-11-10: modo de la decisión ('Individual' o 'Lote'). Las filas anteriores quedan como
    // 'Individual'. Idempotente; el mismo script está en backend/sql/migraciones/.
    await dbContext.Database.ExecuteSqlRawAsync("""
        IF COL_LENGTH('ErrorAreaDerivations', 'DecisionMode') IS NULL
        BEGIN
            ALTER TABLE [ErrorAreaDerivations]
                ADD [DecisionMode] NVARCHAR(20) NOT NULL
                CONSTRAINT [DF_ErrorAreaDerivations_DecisionMode] DEFAULT 'Individual';
        END
        """);

    if (!await dbContext.ErrorCategoryAreas.AnyAsync())
    {
        dbContext.ErrorCategoryAreas.AddRange(
            new ErrorCategoryArea
            {
                CategoryCode = "ITEM_COMBINATION",
                AreaName = "Financiero",
                Description = "Definición y corrección de la combinación contable (GL Account String / Segmentos Contables) asignada a los ítems o servicios facturados. Área alternativa: Datos Maestros.",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            },
            new ErrorCategoryArea
            {
                CategoryCode = "ITEM_COST_CENTER",
                AreaName = "Financiero",
                Description = "Homologación y apertura de centros de costos (GL_CENTRO_COSTO) asociados a los ítems del sistema de facturación en el ERP. Área alternativa: Sistemas.",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            },
            new ErrorCategoryArea
            {
                CategoryCode = "CUSTOMER_CONFIGURATION",
                AreaName = "Financiero",
                Description = "Creación o actualización de clientes, configuración de sitios de cliente (Customer Account Site) y asignación de cuentas contables en ERP Receivables (AR).",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            },
            new ErrorCategoryArea
            {
                CategoryCode = "ITEM_MAPPING",
                AreaName = "Datos Maestros",
                Description = "Homologación y mapeo de códigos de ítems y servicios entre el sistema legado y el catálogo maestro de ERP.",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            },
            new ErrorCategoryArea
            {
                CategoryCode = "DOCUMENT_CONFIGURATION",
                AreaName = "Sistemas",
                Description = "Parametrización de tipos de comprobante fiscal, secuencias de autorización tributaria y fuentes de transacción en el módulo de facturación.",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            },
            new ErrorCategoryArea
            {
                CategoryCode = "INTEGRATION_TECHNICAL",
                AreaName = "Sistemas",
                Description = "Revisión de colas de integración, disponibilidad de web services de Receivables, timeouts de red y fallos de infraestructura.",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            });

        await dbContext.SaveChangesAsync();
        app.Logger.LogInformation("Catálogo de áreas por categoría de error sembrado ({Count} categorías).", 6);
    }
}

app.UseHttpsRedirection();
app.UseCors(CorsPolicyName);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Necesario para pruebas de integración (WebApplicationFactory).
public partial class Program;

