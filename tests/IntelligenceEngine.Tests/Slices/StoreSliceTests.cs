using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Slices.Store;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

/// <summary>
/// Unit tests for the Store slice using the InMemory EF Core provider.
/// </summary>
public sealed class StoreSliceTests
{
    private static InMemoryStoreSlice CreateSlice() =>
        new InMemoryStoreSlice(Guid.NewGuid().ToString());

    [Fact]
    public async Task SaveAndRetrieveById_ReturnsPersistedAsset()
    {
        // Arrange
        var slice = CreateSlice();
        var asset = new Asset
        {
            Id = Guid.NewGuid(),
            Provider = "test-provider",
            ExternalId = "ext-001",
            Title = "Test Asset",
            Description = "A test asset",
        };

        // Act
        var result = await slice.ExecuteAsync(asset);
        var retrieved = await slice.Repository.GetByIdAsync(asset.Id);

        // Assert
        Assert.NotNull(retrieved);
        Assert.Equal(asset.Id, retrieved.Id);
        Assert.Equal(asset.Title, retrieved.Title);
        Assert.Equal(asset.Provider, retrieved.Provider);
        Assert.Equal(asset.ExternalId, retrieved.ExternalId);
        Assert.True(result.WasInserted);
        Assert.False(result.WasUpdated);
    }

    [Fact]
    public async Task ExpiresAt_IsPersistedCorrectly()
    {
        // Arrange
        var slice = CreateSlice();
        var expiresAt = new DateTimeOffset(2030, 6, 15, 12, 0, 0, TimeSpan.Zero);
        var asset = new Asset
        {
            Id = Guid.NewGuid(),
            Provider = "test-provider",
            ExternalId = "ext-002",
            Title = "Expiring Asset",
            ExpiresAt = expiresAt,
        };

        // Act
        await slice.ExecuteAsync(asset);
        var retrieved = await slice.Repository.GetByIdAsync(asset.Id);

        // Assert
        Assert.NotNull(retrieved);
        Assert.Equal(expiresAt, retrieved.ExpiresAt);
    }

    [Fact]
    public async Task ExpiresAt_NullIsPersistedCorrectly()
    {
        // Arrange
        var slice = CreateSlice();
        var asset = new Asset
        {
            Id = Guid.NewGuid(),
            Provider = "test-provider",
            ExternalId = "ext-003",
            Title = "Non-expiring Asset",
            ExpiresAt = null,
        };

        // Act
        await slice.ExecuteAsync(asset);
        var retrieved = await slice.Repository.GetByIdAsync(asset.Id);

        // Assert
        Assert.NotNull(retrieved);
        Assert.Null(retrieved.ExpiresAt);
    }

    [Fact]
    public async Task Upsert_UpdatesExistingAsset()
    {
        // Arrange
        var slice = CreateSlice();
        var id = Guid.NewGuid();
        var asset = new Asset
        {
            Id = id,
            Provider = "test-provider",
            ExternalId = "ext-004",
            Title = "Original Title",
        };

        // Act — insert
        var insertResult = await slice.ExecuteAsync(asset);

        var updated = asset with { Title = "Updated Title" };
        var updateResult = await slice.ExecuteAsync(updated);
        var retrieved = await slice.Repository.GetByIdAsync(id);

        // Assert
        Assert.True(insertResult.WasInserted);
        Assert.True(updateResult.WasUpdated);
        Assert.NotNull(retrieved);
        Assert.Equal("Updated Title", retrieved.Title);
    }

    [Fact]
    public async Task GetByExternalId_ReturnsCorrectAsset()
    {
        // Arrange
        var slice = CreateSlice();
        var asset = new Asset
        {
            Id = Guid.NewGuid(),
            Provider = "my-provider",
            ExternalId = "ext-unique",
            Title = "External ID Test",
        };

        // Act
        await slice.ExecuteAsync(asset);
        var retrieved = await slice.Repository.GetByExternalIdAsync("my-provider", "ext-unique");

        // Assert
        Assert.NotNull(retrieved);
        Assert.Equal(asset.Id, retrieved.Id);
    }

    [Fact]
    public async Task StoreSliceConfig_DefaultBackendIsSqlite()
    {
        var config = new StoreSliceConfig();
        Assert.Equal("sqlite", config.Backend);
    }
}
