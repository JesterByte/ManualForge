using ManualForge.Models;
using Microsoft.EntityFrameworkCore;

namespace ManualForge.Data;

public sealed class ManualForgeDbContext : DbContext
{
    public ManualForgeDbContext(DbContextOptions<ManualForgeDbContext> options)
        : base(options) { }

    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<Scenario> Scenarios => Set<Scenario>();
    public DbSet<Step> Steps => Set<Step>();
    public DbSet<Procedure> Procedures => Set<Procedure>();
    public DbSet<ProcedureStep> ProcedureSteps => Set<ProcedureStep>();
    public DbSet<Asset> Assets => Set<Asset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Project>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Version).HasMaxLength(50).IsRequired();
            entity.Property(e => e.TemplateRelativePath).HasMaxLength(500);

            entity
                .HasMany(e => e.Modules)
                .WithOne(e => e.Project)
                .HasForeignKey(e => e.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasMany(e => e.Procedures)
                .WithOne(e => e.Project)
                .HasForeignKey(e => e.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasMany(e => e.Assets)
                .WithOne(e => e.Project)
                .HasForeignKey(e => e.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Module>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(e => new { e.ProjectId, e.SortOrder });

            entity
                .HasMany(e => e.Scenarios)
                .WithOne(e => e.Module)
                .HasForeignKey(e => e.ModuleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Scenario>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(250).IsRequired();
            entity.HasIndex(e => new { e.ModuleId, e.SortOrder });

            entity
                .HasMany(e => e.Steps)
                .WithOne(e => e.Scenario)
                .HasForeignKey(e => e.ScenarioId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Step>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Instruction).IsRequired();
            entity.HasIndex(e => new { e.ScenarioId, e.SortOrder });
            entity.HasIndex(e => e.ScreenshotId);

            entity
                .HasOne(e => e.Screenshot)
                .WithMany(e => e.Steps)
                .HasForeignKey(e => e.ScreenshotId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Procedure>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(e => e.ProjectId);

            entity
                .HasMany(e => e.Steps)
                .WithOne(e => e.Procedure)
                .HasForeignKey(e => e.ProcedureId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProcedureStep>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Instruction).IsRequired();
            entity.HasIndex(e => new { e.ProcedureId, e.SortOrder });
            entity.HasIndex(e => e.ScreenshotId);

            entity
                .HasOne(e => e.Screenshot)
                .WithMany(e => e.ProcedureSteps)
                .HasForeignKey(e => e.ScreenshotId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Asset>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FileName).HasMaxLength(255).IsRequired();
            entity.Property(e => e.RelativePath).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Sha256).HasMaxLength(64).IsRequired();
            entity.HasIndex(e => new { e.ProjectId, e.Sha256 });
        });
    }
}
