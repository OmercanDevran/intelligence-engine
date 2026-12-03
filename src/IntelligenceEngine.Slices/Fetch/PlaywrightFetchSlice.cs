using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;
using Microsoft.Playwright;

namespace IntelligenceEngine.Slices.Fetch;

/// <summary>
/// Fetches fully JS-rendered HTML using headless Chromium via Microsoft.Playwright.
/// </summary>
[SlicePlugin("playwright", DisplayName = "Playwright JS-Render Fetch")]
public sealed class PlaywrightFetchSlice : IFetchSlice
{
    private readonly PlaywrightConfig _config;

    public PlaywrightFetchSlice(PlaywrightConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public async Task<FetchResult> ExecuteAsync(
        FetchSliceConfig input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Url);

        IPlaywright? playwright = null;
        IBrowser? browser = null;
        try
        {
            playwright = await Playwright.CreateAsync();
            browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = _config.Headless
            });
            var page = await browser.NewPageAsync();
            var response = await page.GotoAsync(input.Url, new PageGotoOptions { Timeout = _config.TimeoutMs });
            var html = await page.ContentAsync();
            var finalUrl = page.Url ?? input.Url;
            var statusCode = response?.Status ?? 200;

            return new FetchResult(html, finalUrl, statusCode);
        }
        catch
        {
            return new FetchResult(string.Empty, input.Url, 0);
        }
        finally
        {
            if (browser is not null)
                await browser.DisposeAsync();
            playwright?.Dispose();
        }
    }
}
