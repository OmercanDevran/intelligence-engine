using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Core.Models;
using IntelligenceEngine.Slices.Store;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace IntelligenceEngine.Tests.Api;

/// <summary>
/// Integration tests for the REST API using WebApplicationFactory with an InMemory store.
/// </summary>
public class ApiIntegrationTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly HttpClient _client;

    public ApiIntegrationTests(ApiWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    // ── POST /crawl ───────────────────────────────────────────────────────────

    [Fact]
    public async Task PostCrawl_WithValidQuery_Returns200AndAsset()
    {
        // Arrange
        var payload = new { query = "Matrix film" };

        // Act
        var response = await _client.PostAsJsonAsync("/crawl", payload);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.TryGetProperty("id", out var idProp),
            "Response should contain an 'id' field");
        Assert.False(string.IsNullOrEmpty(idProp.GetString()),
            "id should not be empty");
    }

    [Fact]
    public async Task PostCrawl_WithEmptyQuery_Returns400()
    {
        // Arrange
        var payload = new { query = "" };

        // Act
        var response = await _client.PostAsJsonAsync("/crawl", payload);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ── GET /assets/{id} ─────────────────────────────────────────────────────

    [Fact]
    public async Task GetAssetById_UnknownId_Returns404()
    {
        // Act
        var response = await _client.GetAsync($"/assets/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetAssetById_ExistingAsset_Returns200AndAsset()
    {
        // Arrange — first crawl to create an asset
        var crawlPayload = new { query = "Inception film" };
        var crawlResponse = await _client.PostAsJsonAsync("/crawl", crawlPayload);
        crawlResponse.EnsureSuccessStatusCode();

        var asset = await crawlResponse.Content.ReadFromJsonAsync<JsonElement>();
        var id = asset.GetProperty("id").GetString();
        Assert.NotNull(id);

        // Act
        var response = await _client.GetAsync($"/assets/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetchedAsset = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, fetchedAsset.GetProperty("id").GetString());
    }

    // ── GET /assets?query= ────────────────────────────────────────────────────

    [Fact]
    public async Task GetAssets_WithQuery_ReturnsArray()
    {
        // Act
        var response = await _client.GetAsync("/assets?query=matrix");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, json.ValueKind);
    }

    [Fact]
    public async Task GetAssets_NoFilter_ReturnsArray()
    {
        // Act
        var response = await _client.GetAsync("/assets");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, json.ValueKind);
    }

    // ── OpenAPI ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task OpenApi_Schema_IsAccessible()
    {
        // Act
        var response = await _client.GetAsync("/openapi/v1.json");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.False(string.IsNullOrEmpty(content), "OpenAPI schema should not be empty");
    }
}

/// <summary>
/// Custom WebApplicationFactory that overrides the DbContext to use InMemory provider.
/// </summary>
public class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Override configuration BEFORE Program.cs reads it.
        // This ensures Program.cs uses InMemory instead of SQLite.
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IntelligenceEngine:StoreProvider"] = "inmemory"
            });
        });

        builder.UseEnvironment("Testing");
    }
}
