using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Mcp.Tools;
using IntelligenceEngine.Pipeline;
using IntelligenceEngine.Slices.Intent;
using IntelligenceEngine.Slices.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace IntelligenceEngine.Tests.Mcp;

/// <summary>
/// Unit tests for MCP tool handler methods, called directly (no transport).
/// </summary>
public class McpToolTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private sealed class MockHttpMessageHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html><body>Test content</body></html>"),
                RequestMessage = request
            });
        }
    }

    private sealed class MockHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client = new(new MockHttpMessageHandler());
        public HttpClient CreateClient(string name) => _client;
    }

    private static IServiceProvider BuildServiceProvider()
    {
        var services = new ServiceCollection();
        var httpClient = new HttpClient(new MockHttpMessageHandler());
        services.AddSingleton<IHttpClientFactory>(new MockHttpClientFactory());
        services.AddSingleton(httpClient);

        // EF Core InMemory database for InMemoryStoreSlice
        services.AddDbContext<AssetDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString()));

        services.AddIntelligencePipeline();
        return services.BuildServiceProvider();
    }

    private static IPipelineBuilder BuildPipelineBuilder()
    {
        var sp = BuildServiceProvider();
        return sp.GetRequiredService<IPipelineBuilder>();
    }

    // ── CrawlAssetTool tests ──────────────────────────────────────────────────

    [Fact]
    public async Task CrawlAsset_ReturnsAsset_WhenCalled()
    {
        // Arrange
        var pipelineBuilder = BuildPipelineBuilder();
        var tool = new CrawlAssetTool(pipelineBuilder);

        // Act
        var asset = await tool.CrawlAssetAsync("The Matrix movie");

        // Assert
        Assert.NotNull(asset);
    }

    [Fact]
    public async Task CrawlAsset_ReturnsAssetWithAssetType_WhenQueryContainsKeyword()
    {
        // Arrange
        var pipelineBuilder = BuildPipelineBuilder();
        var tool = new CrawlAssetTool(pipelineBuilder);

        // Act
        var asset = await tool.CrawlAssetAsync("Harry Potter book");

        // Assert
        Assert.NotNull(asset);
        Assert.Equal("book", asset.AssetType);
    }

    [Fact]
    public async Task CrawlAsset_UsesProvidedConfig_WhenConfigSupplied()
    {
        // Arrange
        var pipelineBuilder = BuildPipelineBuilder();
        var tool = new CrawlAssetTool(pipelineBuilder);

        var config = new EngineConfig
        {
            Pipeline = ["intent"],
            IntentProvider = "keyword"
        };

        // Act
        var asset = await tool.CrawlAssetAsync("Breaking Bad series", config);

        // Assert
        Assert.NotNull(asset);
        Assert.Equal("series", asset.AssetType);
    }

    [Fact]
    public async Task CrawlAsset_UsesDefaultConfig_WhenConfigIsNull()
    {
        // Arrange
        var pipelineBuilder = BuildPipelineBuilder();
        var tool = new CrawlAssetTool(pipelineBuilder);

        // Act — pass null explicitly
        var asset = await tool.CrawlAssetAsync("test query", null);

        // Assert
        Assert.NotNull(asset);
    }

    // ── GetAssetTool tests ────────────────────────────────────────────────────

    [Fact]
    public async Task GetAsset_ReturnsNull_ForUnknownId()
    {
        // Arrange
        var mockRepo = new Mock<IAssetRepository>();
        mockRepo
            .Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Asset?)null);

        var tool = new GetAssetTool(mockRepo.Object);

        // Act
        var result = await tool.GetAssetAsync(Guid.NewGuid().ToString());

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetAsset_ReturnsNull_ForInvalidGuid()
    {
        // Arrange
        var mockRepo = new Mock<IAssetRepository>();
        var tool = new GetAssetTool(mockRepo.Object);

        // Act
        var result = await tool.GetAssetAsync("not-a-valid-guid");

        // Assert
        Assert.Null(result);
        // Verify GetByIdAsync was never called (we bail out early)
        mockRepo.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetAsset_ReturnsAsset_WhenFound()
    {
        // Arrange
        var id = Guid.NewGuid();
        var expectedAsset = new Asset { Id = id, Title = "Found Asset", AssetType = "movie" };

        var mockRepo = new Mock<IAssetRepository>();
        mockRepo
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedAsset);

        var tool = new GetAssetTool(mockRepo.Object);

        // Act
        var result = await tool.GetAssetAsync(id.ToString());

        // Assert
        Assert.NotNull(result);
        Assert.Equal(id, result.Id);
        Assert.Equal("Found Asset", result.Title);
    }

    // ── SearchAssetsTool tests ────────────────────────────────────────────────

    [Fact]
    public async Task SearchAssets_ReturnsEmptyArray_WhenNoTypeProvided()
    {
        // Arrange
        var mockRepo = new Mock<IAssetRepository>();
        var tool = new SearchAssetsTool(mockRepo.Object);

        // Act
        var results = await tool.SearchAssetsAsync("any query");

        // Assert
        Assert.NotNull(results);
        Assert.Empty(results);
    }

    [Fact]
    public async Task SearchAssets_ReturnsEmptyArray_WhenRepositoryReturnsEmpty()
    {
        // Arrange
        var mockRepo = new Mock<IAssetRepository>();
        mockRepo
            .Setup(r => r.ListByProviderAsync("movie", 0, 50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Asset>());

        var tool = new SearchAssetsTool(mockRepo.Object);

        // Act
        var results = await tool.SearchAssetsAsync("matrix", "movie");

        // Assert
        Assert.NotNull(results);
        Assert.Empty(results);
    }

    [Fact]
    public async Task SearchAssets_FiltersResultsByTitle_WhenQueryProvided()
    {
        // Arrange
        var assets = new List<Asset>
        {
            new() { Id = Guid.NewGuid(), Title = "The Matrix", AssetType = "movie", Provider = "movie" },
            new() { Id = Guid.NewGuid(), Title = "Inception", AssetType = "movie", Provider = "movie" },
            new() { Id = Guid.NewGuid(), Title = "The Matrix Reloaded", AssetType = "movie", Provider = "movie" },
        };

        var mockRepo = new Mock<IAssetRepository>();
        mockRepo
            .Setup(r => r.ListByProviderAsync("movie", 0, 50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(assets);

        var tool = new SearchAssetsTool(mockRepo.Object);

        // Act
        var results = await tool.SearchAssetsAsync("matrix", "movie");

        // Assert
        Assert.NotNull(results);
        Assert.Equal(2, results.Count);
        Assert.All(results, a => Assert.Contains("matrix", a.Title, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SearchAssets_ReturnsAll_WhenQueryIsEmpty_AndTypeProvided()
    {
        // Arrange
        var assets = new List<Asset>
        {
            new() { Id = Guid.NewGuid(), Title = "Movie A", AssetType = "movie", Provider = "movie" },
            new() { Id = Guid.NewGuid(), Title = "Movie B", AssetType = "movie", Provider = "movie" },
        };

        var mockRepo = new Mock<IAssetRepository>();
        mockRepo
            .Setup(r => r.ListByProviderAsync("movie", 0, 50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(assets);

        var tool = new SearchAssetsTool(mockRepo.Object);

        // Act
        var results = await tool.SearchAssetsAsync("", "movie");

        // Assert
        Assert.NotNull(results);
        Assert.Equal(2, results.Count);
    }
}
