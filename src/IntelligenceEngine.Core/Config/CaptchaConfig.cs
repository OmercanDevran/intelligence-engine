namespace IntelligenceEngine.Core.Config;

/// <summary>
/// Configuration for the captcha-bypass provider used during web fetching.
/// </summary>
public sealed class CaptchaConfig
{
    /// <summary>
    /// The captcha solver to use (e.g. <c>"2captcha"</c>, <c>"anticaptcha"</c>, <c>"none"</c>).
    /// Defaults to <c>"none"</c>, which disables captcha solving.
    /// </summary>
    public string Provider { get; init; } = "none";

    /// <summary>
    /// API key for the external solver service.
    /// Set to <c>null</c> when no external solver is configured.
    /// </summary>
    public string? ApiKey { get; init; } = null;

    /// <summary>
    /// Maximum time in milliseconds to wait for a captcha solve to complete.
    /// Defaults to <c>60000</c> (60 seconds).
    /// </summary>
    public int TimeoutMs { get; init; } = 60000;

    /// <summary>
    /// Optional override for the solver API base URL.
    /// When <c>null</c>, the provider's default endpoint is used.
    /// </summary>
    public string? EndpointUrl { get; init; } = null;
}
