using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using DocLedger.Core.Entities;

namespace DocLedger.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<FieldDefinition> Fields => Set<FieldDefinition>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<ExtractedValue> Values => Set<ExtractedValue>();
    public DbSet<Transaction> Transactions => Set<Transaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.Property(u => u.Email).HasMaxLength(256).IsRequired();
            e.Property(u => u.DisplayName).HasMaxLength(100).IsRequired();
            e.Property(u => u.PasswordHash).IsRequired();
            e.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<FieldDefinition>(e =>
        {
            e.Property(f => f.Name).HasMaxLength(100).IsRequired();
            e.Property(f => f.Hint).HasMaxLength(300);
            e.Property(f => f.Kind).HasConversion<string>().HasMaxLength(16);
            e.HasOne<User>().WithMany().HasForeignKey(f => f.OwnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(f => new { f.OwnerId, f.Name }).IsUnique();
        });

        modelBuilder.Entity<Document>(e =>
        {
            e.Property(d => d.FileName).HasMaxLength(255).IsRequired();
            e.Property(d => d.Sha256).HasMaxLength(64).IsRequired();
            e.HasOne<User>().WithMany().HasForeignKey(d => d.OwnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(d => new { d.OwnerId, d.Sha256 }).IsUnique();
        });

        modelBuilder.Entity<Transaction>(e =>
        {
            e.Property(t => t.Account).HasMaxLength(100).IsRequired();
            e.Property(t => t.Description).IsRequired();
            e.Property(t => t.Category).HasMaxLength(40).IsRequired();
            e.HasOne(t => t.Document).WithMany(d => d.Transactions)
                .HasForeignKey(t => t.DocumentId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(t => t.DocumentId);
            e.HasIndex(t => t.Date);
        });

        modelBuilder.Entity<ExtractedValue>(e =>
        {
            e.HasOne(v => v.Document).WithMany(d => d.Values)
                .HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(v => v.Field).WithMany()
                .HasForeignKey(v => v.FieldDefinitionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(v => new { v.DocumentId, v.FieldDefinitionId }).IsUnique();
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite returns DateTimes with Kind=Unspecified, which serializes without a "Z".
        // Mark everything as UTC on the way out so clients parse it correctly.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }
}

public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => v,
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

public class NullableUtcDateTimeConverter() : ValueConverter<DateTime?, DateTime?>(
    v => v,
    v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
