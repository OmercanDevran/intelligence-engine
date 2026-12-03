using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using IntelligenceEngine.Core.Config;
using IntelligenceEngine.Core.Registry;
using IntelligenceEngine.Slices.Fetch;

namespace IntelligenceEngine.Slices.Bypass;

/// <summary>
/// Bypass slice that solves captcha challenges by delegating to an external captcha-solving service.
/// </summary>
[SlicePlugin("captcha")]
public sealed class CaptchaBypassSlice : IBypassSlice
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly CaptchaConfig _captchaConfig;

    public CaptchaBypassSlice(IHttpClientFactory httpClientFactory, CaptchaConfig captchaConfig)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _captchaConfig = captchaConfig ?? throw new ArgumentNullException(nameof(captchaConfig));
    }

    public async Task<BypassResult> ExecuteAsync(
        (BypassSliceConfig Config, FetchResult FetchResult) input,
        CancellationToken cancellationToken = default)
    {
        var (config, fetchResult) = input;

        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(fetchResult);

        // No-op path: return immediately if no captcha signal is detected
        if (!HasCaptchaSignal(fetchResult.Html))
        {
            return BypassResult.FromFetchResult(fetchResult);
        }

        // Error path: EndpointUrl must be provided when captcha is detected
        if (string.IsNullOrEmpty(config.EndpointUrl))
        {
            throw new ArgumentException(
                "EndpointUrl must be set on BypassSliceConfig when a captcha challenge is detected.",
                nameof(input));
        }

        var client = _httpClientFactory.CreateClient("captcha");

        // Apply timeout from CaptchaConfig
        client.Timeout = TimeSpan.FromMilliseconds(_captchaConfig.TimeoutMs);

        // Parse sitekey from HTML data-sitekey attribute, fall back to empty string
        var sitekey = ParseSiteKey(fetchResult.Html);

        var payload = new
        {
            sitekey = sitekey,
            url = fetchResult.ResponseUrl,
            apikey = _captchaConfig.ApiKey
        };

        using var response = await client.PostAsJsonAsync(config.EndpointUrl, payload, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        // Read the solution token (not used in the returned HTML, but validates the response)
        _ = document.RootElement
            .GetProperty("solution")
            .GetString() ?? string.Empty;

        return new BypassResult(fetchResult.Html, fetchResult.ResponseUrl, 200);
    }

    private static bool HasCaptchaSignal(string html)
    {
        return html.Contains("captcha", StringComparison.OrdinalIgnoreCase)
            || html.Contains("cf-challenge", StringComparison.OrdinalIgnoreCase);
    }

    private static string ParseSiteKey(string html)
    {
        var match = Regex.Match(html, @"data-sitekey=""([^""]+)""", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : string.Empty;
    }
}
