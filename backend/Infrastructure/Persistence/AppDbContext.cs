using Microsoft.EntityFrameworkCore;
using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Infrastructure.Persistence;

/// <summary>
/// Contexto EF Core de la base de datos propia del aplicativo (Fase 1.3), alojada en SQL Server
/// (instancia local <c>localhost\SQLEXPRESS</c>, base <c>ConciliacionFacturas</c>). Contiene datos que
/// pertenecen al aplicativo: usuarios locales, bitácora de auditoría, catálogo de reglas de
/// diagnóstico y el catálogo paramétrico de sistemas legados/unidades de negocio (Fase 2: ya con
/// datos reales — LEGACY_SYS y sus unidades de negocio). La información de facturas de STG y
/// ERP en la nube proviene de otras fuentes (Stg = SQL Server real on-premise vía SP; ERP/BI =
/// Mock en memoria hasta integrarlos) y nunca se persiste en esta base — ver
/// <c>Infrastructure/Legacy</c>, <c>Infrastructure/STG</c>, <c>Infrastructure/CloudErp</c>.
/// Reemplaza a <c>AppIdentityDbContext</c> (SQLite, Fase 1.2), que solo cubría la tabla Users.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AuditLogEntry> AuditLogEntries => Set<AuditLogEntry>();
    public DbSet<DiagnosticRule> DiagnosticRules => Set<DiagnosticRule>();
    public DbSet<LegacySystem> LegacySystems => Set<LegacySystem>();
    public DbSet<BusinessUnit> BusinessUnits => Set<BusinessUnit>();
    public DbSet<DocumentTypeMapping> DocumentTypeMappings => Set<DocumentTypeMapping>();
    public DbSet<ErrorCategoryArea> ErrorCategoryAreas => Set<ErrorCategoryArea>();
    public DbSet<ErrorAreaDerivation> ErrorAreaDerivations => Set<ErrorAreaDerivation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(u => u.Id);

            entity.Property(u => u.EmailEncrypted).IsRequired();
            entity.Property(u => u.EmailHash).IsRequired().HasMaxLength(64);
            entity.HasIndex(u => u.EmailHash).IsUnique();

            entity.Property(u => u.PasswordHash).IsRequired();
            entity.Property(u => u.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
        });

        modelBuilder.Entity<AuditLogEntry>(entity =>
        {
            entity.ToTable("AuditLogEntries");
            entity.HasKey(a => a.Id);

            entity.Property(a => a.UserId).IsRequired().HasMaxLength(64);
            entity.Property(a => a.UserEmail).IsRequired().HasMaxLength(256);
            entity.Property(a => a.Action).IsRequired().HasMaxLength(100);
            entity.Property(a => a.LegacySystemCode).HasMaxLength(50);
            entity.Property(a => a.BusinessUnitCode).HasMaxLength(50);
            entity.Property(a => a.DocumentNumber).HasMaxLength(50);
            entity.Property(a => a.PreviousStatus).HasMaxLength(50);
            entity.Property(a => a.NewStatus).HasMaxLength(50);
            entity.Property(a => a.Result).IsRequired().HasMaxLength(20);
            entity.Property(a => a.IpAddress).HasMaxLength(64);
            entity.HasIndex(a => a.CreatedAt);
        });

        modelBuilder.Entity<DiagnosticRule>(entity =>
        {
            entity.ToTable("DiagnosticRules");
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Id).ValueGeneratedNever();

            entity.Property(d => d.Pattern).IsRequired().HasMaxLength(200);
            entity.Property(d => d.Category).IsRequired().HasMaxLength(100);
            entity.Property(d => d.Description).IsRequired().HasMaxLength(500);
            entity.Property(d => d.ProbableCause).IsRequired().HasMaxLength(500);
            entity.Property(d => d.RecommendedAction).IsRequired().HasMaxLength(500);
            entity.Property(d => d.Severity).HasConversion<string>().HasMaxLength(20).IsRequired();
        });

        modelBuilder.Entity<LegacySystem>(entity =>
        {
            entity.ToTable("LegacySystems");
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Id).ValueGeneratedNever();

            entity.Property(l => l.Code).IsRequired().HasMaxLength(30);
            entity.Property(l => l.DisplayName).IsRequired().HasMaxLength(200);
            entity.HasIndex(l => l.Code).IsUnique();
        });

        modelBuilder.Entity<BusinessUnit>(entity =>
        {
            entity.ToTable("BusinessUnits");
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Id).ValueGeneratedNever();

            entity.Property(b => b.Code).IsRequired().HasMaxLength(10);
            entity.Property(b => b.DisplayName).IsRequired().HasMaxLength(200);
            entity.Property(b => b.ErpOrganizationName).IsRequired().HasMaxLength(200);
            entity.HasIndex(b => new { b.LegacySystemId, b.Code }).IsUnique();
        });

        modelBuilder.Entity<DocumentTypeMapping>(entity =>
        {
            entity.ToTable("DocumentTypeMappings");
            entity.HasKey(d => d.Id);

            entity.Property(d => d.LegacySystemId).IsRequired();
            entity.Property(d => d.LegacyValue).IsRequired().HasMaxLength(100);
            entity.Property(d => d.ErpValue).IsRequired().HasMaxLength(100);
            entity.Property(d => d.IsActive).IsRequired().HasDefaultValue(true);
            entity.HasIndex(d => new { d.LegacySystemId, d.LegacyValue }).IsUnique();
        });

        modelBuilder.Entity<ErrorCategoryArea>(entity =>
        {
            entity.ToTable("ErrorCategoryAreas");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.CategoryCode).IsRequired().HasMaxLength(100);
            entity.Property(e => e.AreaName).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.ResponsibleRole).HasMaxLength(100);
            entity.Property(e => e.EscalationContact).HasMaxLength(150);
            entity.Property(e => e.EstimatedResolutionTime).HasMaxLength(50);
            entity.HasIndex(e => e.CategoryCode).IsUnique();
        });

        modelBuilder.Entity<ErrorAreaDerivation>(entity =>
        {
            entity.ToTable("ErrorAreaDerivations");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.LegacySystemCode).IsRequired().HasMaxLength(50);
            entity.Property(e => e.BusinessUnitCode).IsRequired().HasMaxLength(10);
            entity.Property(e => e.DocumentNumber).IsRequired().HasMaxLength(100);
            entity.Property(e => e.PredictedCategory).HasMaxLength(100);
            entity.Property(e => e.ModelVersion).HasMaxLength(100);
            entity.Property(e => e.SuggestedAreaName).IsRequired().HasMaxLength(150);
            entity.Property(e => e.FinalAreaName).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Comment).HasMaxLength(500);
            entity.Property(e => e.DecisionMode).IsRequired().HasMaxLength(20).HasDefaultValue("Individual");
            entity.Property(e => e.DecidedByEmail).IsRequired().HasMaxLength(256);
            entity.HasIndex(e => new { e.LegacySystemCode, e.BusinessUnitCode, e.DocumentNumber, e.DecidedAtUtc });
        });
    }
}
