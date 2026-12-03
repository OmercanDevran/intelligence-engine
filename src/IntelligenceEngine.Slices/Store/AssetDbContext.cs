using Microsoft.EntityFrameworkCore;
using IntelligenceEngine.Core.Models;

namespace IntelligenceEngine.Slices.Store;

/// <summary>
/// EF Core DbContext for Asset aggregates.
/// </summary>
public sealed class AssetDbContext : DbContext
{
    public AssetDbContext(DbContextOptions<AssetDbContext> options) : base(options) { }

    public DbSet<AssetEntity> Assets => Set<AssetEntity>();
    public DbSet<AssetMediaEntity> AssetMedia => Set<AssetMediaEntity>();
    public DbSet<AssetLinkEntity> AssetLinks => Set<AssetLinkEntity>();
    public DbSet<AssetPersonEntity> AssetPeople => Set<AssetPersonEntity>();
    public DbSet<SourceRecordEntity> SourceRecords => Set<SourceRecordEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AssetEntity>(e =>
        {
            e.ToTable("Assets");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Provider).IsRequired().HasMaxLength(256);
            e.Property(x => x.ExternalId).IsRequired().HasMaxLength(512);
            e.Property(x => x.AssetType).IsRequired().HasMaxLength(128);
            e.Property(x => x.Title).IsRequired().HasMaxLength(1024);
            e.Property(x => x.Description);
            e.Property(x => x.PublishedAt);
            e.Property(x => x.CreatedAt).IsRequired();
            e.Property(x => x.UpdatedAt).IsRequired();
            e.Property(x => x.ExpiresAt);
            e.Property(x => x.RawMetadata).HasColumnType("TEXT");
            e.Property(x => x.Enrichments).HasColumnType("TEXT");

            e.HasMany(x => x.Media).WithOne().HasForeignKey(m => m.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Links).WithOne().HasForeignKey(l => l.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.People).WithOne().HasForeignKey(p => p.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Sources).WithOne().HasForeignKey(s => s.AssetId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(x => new { x.Provider, x.ExternalId }).IsUnique();
        });

        modelBuilder.Entity<AssetMediaEntity>(e =>
        {
            e.ToTable("AssetMedia");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.AssetId).IsRequired();
            e.Property(x => x.MediaType).IsRequired().HasMaxLength(64);
            e.Property(x => x.Url).IsRequired().HasMaxLength(2048);
            e.Property(x => x.MimeType).HasMaxLength(128);
            e.Property(x => x.AltText).HasMaxLength(512);
        });

        modelBuilder.Entity<AssetLinkEntity>(e =>
        {
            e.ToTable("AssetLinks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.AssetId).IsRequired();
            e.Property(x => x.Rel).IsRequired().HasMaxLength(64);
            e.Property(x => x.Href).IsRequired().HasMaxLength(2048);
            e.Property(x => x.Label).HasMaxLength(256);
            e.Property(x => x.MediaType).HasMaxLength(128);
        });

        modelBuilder.Entity<AssetPersonEntity>(e =>
        {
            e.ToTable("AssetPeople");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.AssetId).IsRequired();
            e.Property(x => x.Role).IsRequired().HasMaxLength(64);
            e.Property(x => x.Name).IsRequired().HasMaxLength(256);
            e.Property(x => x.ExternalId).HasMaxLength(512);
            e.Property(x => x.ProfileUrl).HasMaxLength(2048);
            e.Property(x => x.AvatarUrl).HasMaxLength(2048);
        });

        modelBuilder.Entity<SourceRecordEntity>(e =>
        {
            e.ToTable("SourceRecords");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.AssetId).IsRequired();
            e.Property(x => x.Provider).IsRequired().HasMaxLength(256);
            e.Property(x => x.RunId).HasMaxLength(256);
            e.Property(x => x.FetchedAt).IsRequired();
            e.Property(x => x.SourceUrl).HasMaxLength(2048);
            e.Property(x => x.ETag).HasMaxLength(256);
            e.Property(x => x.Checksum).HasMaxLength(256);
        });
    }
}

// ─── EF entity classes (mutable, used only by persistence layer) ────────────

public sealed class AssetEntity
{
    public Guid Id { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string ExternalId { get; set; } = string.Empty;
    public string AssetType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string? RawMetadata { get; set; }
    public string? Enrichments { get; set; }

    public List<AssetMediaEntity> Media { get; set; } = [];
    public List<AssetLinkEntity> Links { get; set; } = [];
    public List<AssetPersonEntity> People { get; set; } = [];
    public List<SourceRecordEntity> Sources { get; set; } = [];
}

public sealed class AssetMediaEntity
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
    public string MediaType { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? MimeType { get; set; }
    public long? FileSizeBytes { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? DurationSeconds { get; set; }
    public string? AltText { get; set; }
    public int SortOrder { get; set; }
}

public sealed class AssetLinkEntity
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
    public string Rel { get; set; } = string.Empty;
    public string Href { get; set; } = string.Empty;
    public string? Label { get; set; }
    public string? MediaType { get; set; }
}

public sealed class AssetPersonEntity
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ExternalId { get; set; }
    public string? ProfileUrl { get; set; }
    public string? AvatarUrl { get; set; }
}

public sealed class SourceRecordEntity
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string? RunId { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
    public string? SourceUrl { get; set; }
    public string? ETag { get; set; }
    public string? Checksum { get; set; }
}
