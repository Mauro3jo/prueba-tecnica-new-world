using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NewWorld.Api.Models;

namespace NewWorld.Api.Data;
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Inspection> Inspections => Set<Inspection>();
    public DbSet<InspectionEvent> InspectionEvents => Set<InspectionEvent>();
    public DbSet<CreationAttempt> CreationAttempts => Set<CreationAttempt>();
    public DbSet<DemoSeedRun> DemoSeedRuns => Set<DemoSeedRun>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<CreationAttempt>(entity =>
        {
            entity.HasKey(x => new { x.ActorId, x.Key });
            entity.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired();
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Inspection>().WithMany().HasForeignKey(x => x.InspectionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<DemoSeedRun>(entity => { entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasMaxLength(96); });
        builder.Entity<Inspection>(entity =>
        {
            entity.ToTable("Inspections", table =>
            {
                table.HasCheckConstraint("CK_Inspection_VinLength", "char_length(\"Vin\") = 17");
                table.HasCheckConstraint("CK_Inspection_State", "\"State\" IN ('Pending', 'Approved', 'Rejected')");
                table.HasCheckConstraint("CK_Inspection_DocumentYear", "\"DocumentYear\" IS NULL OR \"DocumentYear\" BETWEEN 1000 AND 9999");
                table.HasCheckConstraint("CK_Inspection_Version", "\"Version\" > 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Vin).HasMaxLength(17).IsRequired();
            entity.Property(x => x.DecodeProfile).HasMaxLength(40).HasDefaultValue("unspecified").IsRequired();
            entity.Property(x => x.NonApplicabilityBasis).HasMaxLength(300).IsRequired();
            entity.Property(x => x.DocumentManufacturer).HasMaxLength(160).IsRequired();
            entity.Property(x => x.DocumentCountry).HasMaxLength(100).IsRequired();
            entity.Property(x => x.VinReportJson).HasColumnType("jsonb");
            entity.Property(x => x.State).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Observations).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Differences).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Version).IsConcurrencyToken().HasDefaultValue(1L);
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.Vin);
            entity.HasIndex(x => new { x.CreatedAt, x.Id });
            entity.HasIndex(x => new { x.State, x.CreatedAt, x.Id });
        });
        builder.Entity<InspectionEvent>(entity =>
        {
            entity.ToTable("InspectionEvents", table => table.HasCheckConstraint("CK_Event_Kind", "\"Kind\" IN ('Created', 'Approved', 'Rejected')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(x => x.Note).HasMaxLength(2000).IsRequired();
            entity.HasOne<Inspection>().WithMany().HasForeignKey(x => x.InspectionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.InspectionId, x.OccurredAt, x.Id });
        });
    }
    private void AdvanceVersions()
    {
        foreach (var entry in ChangeTracker.Entries<Inspection>())
        {
            var version = entry.Property(x => x.Version);
            if (entry.State == EntityState.Added) version.CurrentValue = 1;
            else if (entry.State == EntityState.Modified) version.CurrentValue = checked(version.OriginalValue + 1);
        }
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    { AdvanceVersions(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    { AdvanceVersions(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken); }
}
