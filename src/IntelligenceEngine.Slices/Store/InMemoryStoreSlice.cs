using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Store;

/// <summary>
/// Store slice backed by EF Core InMemory provider — suitable for unit tests.
/// </summary>
[SlicePlugin("inmemory")]
public sealed class InMemoryStoreSlice : IStoreSlice
{
    private readonly AssetDbContext _db;

    [ActivatorUtilitiesConstructor]
    public InMemoryStoreSlice(AssetDbContext db)
    {
        _db = db;
        Repository = new EfAssetRepository(db);
    }

    /// <summary>Creates an isolated InMemory database with the given database name.</summary>
    public InMemoryStoreSlice(string? databaseName = null)
    {
        var options = new DbContextOptionsBuilder<AssetDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString())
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
