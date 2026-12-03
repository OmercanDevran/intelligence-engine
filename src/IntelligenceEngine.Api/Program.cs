using IntelligenceEngine.Api.Endpoints;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Interfaces;
using IntelligenceEngine.Pipeline;
using IntelligenceEngine.Slices.Fetch;
using IntelligenceEngine.Slices.Store;
using Microsoft.EntityFrameworkCore;
using Polly;
using Polly.Extensions.Http;

var builder = WebApplication.CreateBuilder(args);

// ── Services ────────────────────────────────────────────────────────────────

// Bind engine config from appsettings.json
var engineConfig = builder.Configuration
    .GetSection(EngineConfig.SectionName)
    .Get<EngineConfig>() ?? new EngineConfig();

// If running in Testing environment, force InMemory store provider
var isTestingEnv = builder.Environment.EnvironmentName
    .Equals("Testing", StringComparison.OrdinalIgnoreCase);
if (isTestingEnv)
{
    engineConfig = new EngineConfig
    {
        Pipeline = engineConfig.Pipeline,
        IntentProvider = engineConfig.IntentProvider,
        FetchProvider = engineConfig.FetchProvider,
        BypassProvider = engineConfig.BypassProvider,
        ExtractProvider = engineConfig.ExtractProvider,
        EnrichProvider = engineConfig.EnrichProvider,
        StoreProvider = "inmemory",
        Bypass = engineConfig.Bypass,
        Download = engineConfig.Download,
        Store = engineConfig.Store,
        Llm = engineConfig.Llm,
        SearXng = engineConfig.SearXng,
        Crawl = engineConfig.Crawl,
        Fetch = engineConfig.Fetch,
        Playwright = engineConfig.Playwright,
        SearchMode = engineConfig.SearchMode,
        DeepThink = engineConfig.DeepThink,
        Captcha = engineConfig.Captcha,
    };
}

builder.Services.AddSingleton(engineConfig);

// Register LLM config so slices (LlmIntentSlice, LlmExtractSlice) can get it via DI
builder.Services.AddSingleton(engineConfig.Llm);

// Register SearXNG config so SearXngFetchSlice can get it via DI
builder.Services.AddSingleton(engineConfig.SearXng);

// Register Crawl config so crawling slices can get it via DI
builder.Services.AddSingleton(engineConfig.Crawl);

// Register Fetch config so fetch slices can get it via DI
builder.Services.AddSingleton(engineConfig.Fetch);

// Register Playwright config so PlaywrightFetchSlice can get it via DI
builder.Services.AddSingleton(engineConfig.Playwright);

// Register SearchMode config so DeepSearchSlice can get it via DI
builder.Services.AddSingleton(engineConfig.SearchMode);

// Register DeepThink config so DeepThinkSlice can get it via DI
builder.Services.AddSingleton(engineConfig.DeepThink);

// Register Captcha config so captcha-bypass slices can get it via DI
builder.Services.AddSingleton(engineConfig.Captcha);

// Register pipeline
builder.Services.AddIntelligencePipeline();

// Override PipelineBuilder as Scoped so it captures the request-scoped IServiceProvider,
// enabling proper resolution of scoped services (e.g., AssetDbContext) within slices.
builder.Services.AddScoped<IPipelineBuilder, PipelineBuilder>();

// Register HTTP client for fetch/bypass slices
builder.Services.AddHttpClient();

// Register named "fetch" HttpClient for HttpDirectFetchSlice with exponential-backoff
// retry policy that retries on HTTP 429 (Too Many Requests) and 503 (Service Unavailable).
var downloadConfig = engineConfig.Download;
var retryPolicy = HttpPolicyExtensions
    .HandleTransientHttpError()
    .OrResult(r => r.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
    .WaitAndRetryAsync(
        retryCount: downloadConfig.RetryCount,
        sleepDurationProvider: attempt =>
            TimeSpan.FromTicks(downloadConfig.RetryDelay.Ticks * (long)Math.Pow(2, attempt - 1)));

builder.Services.AddHttpClient<HttpDirectFetchSlice>()
    .AddPolicyHandler(retryPolicy);

// Register EF Core DbContext based on store provider OR environment
// If ASPNETCORE_ENVIRONMENT is "Testing" use InMemory regardless of config
var storeProvider = isTestingEnv
    ? "inmemory"
    : engineConfig.StoreProvider.ToLowerInvariant();

if (storeProvider == "sqlite")
{
    var connStr = engineConfig.Store.ConnectionString.Length > 0
        ? engineConfig.Store.ConnectionString
        : "Data Source=intelligence.db";

    var csBuilder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connStr);
    if (!string.IsNullOrWhiteSpace(csBuilder.DataSource) &&
        !string.Equals(csBuilder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(csBuilder.DataSource));
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);
    }

    builder.Services.AddDbContext<AssetDbContext>(opts =>
        opts.UseSqlite(connStr));
}
else
{
    // InMemory fallback (used in Development and tests)
    // Use a fixed name so all scopes share the same in-memory database within a process
    var inMemoryDbName = $"IntelligenceEngine_{Guid.NewGuid()}";
    builder.Services.AddDbContext<AssetDbContext>(opts =>
        opts.UseInMemoryDatabase(inMemoryDbName));
}

// Register IAssetRepository backed by EF
builder.Services.AddScoped<IAssetRepository, EfAssetRepository>();

// Register IPipeline as scoped (built per-request using DI-resolved config)
builder.Services.AddScoped<IntelligenceEngine.Pipeline.IPipeline>(sp =>
{
    var pipelineBuilder = sp.GetRequiredService<IPipelineBuilder>();
    var config = sp.GetRequiredService<EngineConfig>();
    return pipelineBuilder.Build(config);
});

// OpenAPI / Swagger
builder.Services.AddOpenApi();

// ── App ──────────────────────────────────────────────────────────────────────

var app = builder.Build();

// Ensure DB is created and lightweight columns exist (SQLite / InMemory)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AssetDbContext>();
    db.Database.EnsureCreated();

    if (storeProvider == "sqlite")
    {
        db.Database.OpenConnection();
        try
        {
            using var checkCmd = db.Database.GetDbConnection().CreateCommand();
            checkCmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Assets') WHERE name = 'AssetType';";
            var hasAssetType = Convert.ToInt32(checkCmd.ExecuteScalar()) > 0;
            if (!hasAssetType)
            {
                using var alterCmd = db.Database.GetDbConnection().CreateCommand();
                alterCmd.CommandText = "ALTER TABLE Assets ADD COLUMN AssetType TEXT NOT NULL DEFAULT '';";
                alterCmd.ExecuteNonQuery();
            }
        }
        finally
        {
            db.Database.CloseConnection();
        }
    }
}

app.MapOpenApi();

app.MapGet("/health", async (AssetDbContext db, EngineConfig cfg, CancellationToken ct) =>
{
    var canConnect = await db.Database.CanConnectAsync(ct);
    return canConnect
        ? Results.Ok(new
        {
            status = "healthy",
            intentProvider = cfg.IntentProvider,
            fetchProvider = cfg.FetchProvider,
            extractProvider = cfg.ExtractProvider,
            enrichProvider = cfg.EnrichProvider,
            storeProvider = cfg.StoreProvider
        })
        : Results.Problem("Database connectivity check failed.", statusCode: StatusCodes.Status503ServiceUnavailable);
})
.WithName("HealthCheck")
.WithTags("Health");

// Map endpoint groups
app.MapCrawlEndpoints();
app.MapAssetsEndpoints();

app.Run();

// Make Program class accessible to WebApplicationFactory in tests
public partial class Program { }
