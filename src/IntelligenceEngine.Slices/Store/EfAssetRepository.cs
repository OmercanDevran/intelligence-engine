using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;

namespace IntelligenceEngine.Slices.Store;

/// <summary>
/// EF Core implementation of <see cref="IAssetRepository"/> backed by <see cref="AssetDbContext"/>.
/// </summary>
public sealed class EfAssetRepository : IAssetRepository
{
    private readonly AssetDbContext _db;

    public EfAssetRepository(AssetDbContext db) => _db = db;

    public async Task<Asset?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.Assets
            .Include(a => a.Media)
            .Include(a => a.Links)
            .Include(a => a.People)
            .Include(a => a.Sources)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        return entity is null ? null : MapToDomain(entity);
    }

    public async Task<Asset?> GetByExternalIdAsync(string provider, string externalId, CancellationToken cancellationToken = default)
    {
        var entity = await _db.Assets
            .Include(a => a.Media)
            .Include(a => a.Links)
            .Include(a => a.People)
            .Include(a => a.Sources)
            .FirstOrDefaultAsync(a => a.Provider == provider && a.ExternalId == externalId, cancellationToken);

        return entity is null ? null : MapToDomain(entity);
    }

    public async Task<IReadOnlyList<Asset>> ListByProviderAsync(string provider, int skip = 0, int take = 50, CancellationToken cancellationToken = default)
    {
        var entities = await _db.Assets
            .Include(a => a.Media)
            .Include(a => a.Links)
            .Include(a => a.People)
            .Include(a => a.Sources)
            .Where(a => a.Provider == provider)
            .OrderByDescending(a => a.CreatedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return entities.Select(MapToDomain).ToList();
    }

    public async Task<Asset> UpsertAsync(Asset asset, CancellationToken cancellationToken = default)
    {
        var existing = await _db.Assets
            .Include(a => a.Media)
            .Include(a => a.Links)
            .Include(a => a.People)
            .Include(a => a.Sources)
            .FirstOrDefaultAsync(a => a.Id == asset.Id, cancellationToken);

        if (existing is null)
        {
            var entity = MapToEntity(asset);
            _db.Assets.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return asset;
        }

        // Update scalar fields
        existing.Provider = asset.Provider;
        existing.ExternalId = asset.ExternalId;
        existing.Title = asset.Title;
        existing.Description = asset.Description;
        existing.PublishedAt = asset.PublishedAt;
        existing.UpdatedAt = asset.UpdatedAt;
        existing.ExpiresAt = asset.ExpiresAt;
        existing.RawMetadata = asset.RawMetadata is not null
            ? asset.RawMetadata.RootElement.GetRawText() : null;
        existing.Enrichments = asset.Enrichments is not null
            ? asset.Enrichments.RootElement.GetRawText() : null;

        // Replace child collections
        _db.AssetMedia.RemoveRange(existing.Media);
        _db.AssetLinks.RemoveRange(existing.Links);
        _db.AssetPeople.RemoveRange(existing.People);
        _db.SourceRecords.RemoveRange(existing.Sources);

        existing.Media = asset.Media.Select(m => MapMedia(m)).ToList();
        existing.Links = asset.Links.Select(l => MapLink(l)).ToList();
        existing.People = asset.People.Select(p => MapPerson(p)).ToList();
        existing.Sources = asset.Sources.Select(s => MapSource(s)).ToList();

        await _db.SaveChangesAsync(cancellationToken);
        return asset;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.Assets.FindAsync([id], cancellationToken);
        if (entity is not null)
        {
            _db.Assets.Remove(entity);
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    // ─── Mapping helpers ────────────────────────────────────────────────────

    private static Asset MapToDomain(AssetEntity e) => new()
    {
        Id = e.Id,
        Provider = e.Provider,
        ExternalId = e.ExternalId,
        Title = e.Title,
        Description = e.Description,
        PublishedAt = e.PublishedAt,
        CreatedAt = e.CreatedAt,
        UpdatedAt = e.UpdatedAt,
        ExpiresAt = e.ExpiresAt,
        RawMetadata = e.RawMetadata is not null ? JsonDocument.Parse(e.RawMetadata) : null,
        Enrichments = e.Enrichments is not null ? JsonDocument.Parse(e.Enrichments) : null,
        Media = e.Media.Select(m => new AssetMedia
        {
            Id = m.Id,
            AssetId = m.AssetId,
            MediaType = m.MediaType,
            Url = m.Url,
            MimeType = m.MimeType,
            FileSizeBytes = m.FileSizeBytes,
            Width = m.Width,
            Height = m.Height,
            DurationSeconds = m.DurationSeconds,
            AltText = m.AltText,
            SortOrder = m.SortOrder,
        }).ToList(),
        Links = e.Links.Select(l => new AssetLink
        {
            Id = l.Id,
            AssetId = l.AssetId,
            Rel = l.Rel,
            Href = l.Href,
            Label = l.Label,
            MediaType = l.MediaType,
        }).ToList(),
        People = e.People.Select(p => new AssetPerson
        {
            Id = p.Id,
            AssetId = p.AssetId,
            Role = p.Role,
            Name = p.Name,
            ExternalId = p.ExternalId,
            ProfileUrl = p.ProfileUrl,
            AvatarUrl = p.AvatarUrl,
        }).ToList(),
        Sources = e.Sources.Select(s => new SourceRecord
        {
            Id = s.Id,
            AssetId = s.AssetId,
            Provider = s.Provider,
            RunId = s.RunId,
            FetchedAt = s.FetchedAt,
            SourceUrl = s.SourceUrl,
            ETag = s.ETag,
            Checksum = s.Checksum,
        }).ToList(),
    };

    private static AssetEntity MapToEntity(Asset a) => new()
    {
        Id = a.Id,
        Provider = a.Provider,
        ExternalId = a.ExternalId,
        Title = a.Title,
        Description = a.Description,
        PublishedAt = a.PublishedAt,
        CreatedAt = a.CreatedAt,
        UpdatedAt = a.UpdatedAt,
        ExpiresAt = a.ExpiresAt,
        RawMetadata = a.RawMetadata?.RootElement.GetRawText(),
        Enrichments = a.Enrichments?.RootElement.GetRawText(),
        Media = a.Media.Select(m => MapMedia(m)).ToList(),
        Links = a.Links.Select(l => MapLink(l)).ToList(),
        People = a.People.Select(p => MapPerson(p)).ToList(),
        Sources = a.Sources.Select(s => MapSource(s)).ToList(),
    };

    private static AssetMediaEntity MapMedia(AssetMedia m) => new()
    {
        Id = m.Id,
        AssetId = m.AssetId,
        MediaType = m.MediaType,
        Url = m.Url,
        MimeType = m.MimeType,
        FileSizeBytes = m.FileSizeBytes,
        Width = m.Width,
        Height = m.Height,
        DurationSeconds = m.DurationSeconds,
        AltText = m.AltText,
        SortOrder = m.SortOrder,
    };

    private static AssetLinkEntity MapLink(AssetLink l) => new()
    {
        Id = l.Id,
        AssetId = l.AssetId,
        Rel = l.Rel,
        Href = l.Href,
        Label = l.Label,
        MediaType = l.MediaType,
    };

    private static AssetPersonEntity MapPerson(AssetPerson p) => new()
    {
        Id = p.Id,
        AssetId = p.AssetId,
        Role = p.Role,
        Name = p.Name,
        ExternalId = p.ExternalId,
        ProfileUrl = p.ProfileUrl,
        AvatarUrl = p.AvatarUrl,
    };

    private static SourceRecordEntity MapSource(SourceRecord s) => new()
    {
        Id = s.Id,
        AssetId = s.AssetId,
        Provider = s.Provider,
        RunId = s.RunId,
        FetchedAt = s.FetchedAt,
        SourceUrl = s.SourceUrl,
        ETag = s.ETag,
        Checksum = s.Checksum,
    };
}
