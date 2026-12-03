namespace IntelligenceEngine.Slices.Bypass;

/// <summary>
/// Runtime configuration for the captcha-bypass slice.
/// </summary>
public sealed record CaptchaSliceConfig(
    string Provider = "none",
    string? ApiKey = null,
    int TimeoutMs = 60000,
    string? EndpointUrl = null);
