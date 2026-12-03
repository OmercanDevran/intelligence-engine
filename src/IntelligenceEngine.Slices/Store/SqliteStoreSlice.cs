using Microsoft.EntityFrameworkCore;
using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Store;

/// <summary>
/// Store slice backed by SQLite via EF Core.
/// </summary>
[SlicePlugin("sqlite")]
public sealed class SqliteStoreSlice : IStoreSlice
{
    private readonly AssetDbContext _db;

    public SqliteStoreSlice(AssetDbContext db)
    {
        _db = db;
        Repository = new EfAssetRepository(db);
    }

    public SqliteStoreSlice(string connectionString)
    {
        var options = new DbContextOptionsBuilder<AssetDbContext>()
            .UseSqlite(connectionString)
            .Options;
        _db = new AssetDbContext(options);
        Repository = new EfAssetRepository(_db);
    }

    public IAssetRepository Repository { get; }

    public async Task<StoreResult> ExecuteAsync(Asset input, CancellationToken cancellationToken = default)
    {
        var existing = await _db.Assets.AnyAsync(
            a => a.Id == input.Id ||
                 (!string.IsNullOrEmpty(input.Provider) &&
                  !string.IsNullOrEmpty(input.ExternalId) &&
                  a.Provider == input.Provider &&
                  a.ExternalId == input.ExternalId),
            cancellationToken);
        var saved = await Repository.UpsertAsync(input, cancellationToken);
        return new StoreResult
        {
            Asset = saved,
            WasInserted = !existing,
            WasUpdated = existing,
        };
    }
}
