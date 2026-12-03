using System.Text.Json;
using IntelligenceEngine.Slices.Extract;
using Xunit;

namespace IntelligenceEngine.Tests.Slices;

public class ExtractSliceTests
{
    // ── HtmlToMarkdownExtractSlice ────────────────────────────────────────────

    [Fact]
    public async Task HtmlToMarkdown_H1_ProducesMarkdownHeading()
    {
        var slice = new HtmlToMarkdownExtractSlice();
        var result = await slice.ExecuteAsync("<h1>Matrix</h1><p>Sci-fi film</p>");

        Assert.Contains("# Matrix", result.Markdown);
    }

    [Fact]
    public async Task HtmlToMarkdown_StripsTags_LeavesText()
    {
        var slice = new HtmlToMarkdownExtractSlice();
        var result = await slice.ExecuteAsync("<p>Hello <strong>world</strong></p>");

        Assert.Contains("world", result.Markdown);
        Assert.DoesNotContain("<p>", result.Markdown);
        Assert.DoesNotContain("<strong>", result.Markdown);
    }

    [Fact]
    public async Task HtmlToMarkdown_EmptyInput_ReturnsEmptyMarkdown()
    {
        var slice = new HtmlToMarkdownExtractSlice();
        var result = await slice.ExecuteAsync("");

        Assert.Equal(string.Empty, result.Markdown);
    }

    [Fact]
    public async Task HtmlToMarkdown_NoDataField()
    {
        var slice = new HtmlToMarkdownExtractSlice();
        var result = await slice.ExecuteAsync("<h1>Test</h1>");

        Assert.Null(result.Data);
    }

    [Fact]
    public async Task HtmlToMarkdown_MultipleHeadings()
    {
        var slice = new HtmlToMarkdownExtractSlice();
        var result = await slice.ExecuteAsync("<h1>Title</h1><h2>Subtitle</h2>");

        Assert.Contains("# Title", result.Markdown);
        Assert.Contains("## Subtitle", result.Markdown);
    }

    // ── LlmStubExtractSlice ───────────────────────────────────────────────────

    [Fact]
    public async Task LlmStub_ReturnsNonNullJsonDocument()
    {
        var slice = new LlmStubExtractSlice();
        var result = await slice.ExecuteAsync("<h1>Matrix</h1>");

        Assert.NotNull(result.Data);
    }

    [Fact]
    public async Task LlmStub_JsonDocument_IsValidJson()
    {
        var slice = new LlmStubExtractSlice();
        var result = await slice.ExecuteAsync("any input");

        Assert.NotNull(result.Data);
        // Verify the document can be round-tripped without throwing
        var json = result.Data!.RootElement.GetRawText();
        var reparsed = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Object, reparsed.RootElement.ValueKind);
    }

    [Fact]
    public async Task LlmStub_DoesNotThrow_WithoutNetworkCalls()
    {
        // This test simply validates no exception is thrown (no network is involved)
        var slice = new LlmStubExtractSlice();
        var exception = await Record.ExceptionAsync(() => slice.ExecuteAsync("test"));
        Assert.Null(exception);
    }

    [Fact]
    public async Task LlmStub_ReturnsMarkdown_EqualToInput()
    {
        var slice = new LlmStubExtractSlice();
        const string input = "<p>Hello World</p>";
        var result = await slice.ExecuteAsync(input);

        Assert.Equal(input, result.Markdown);
    }

    // ── IExtractSlice interface ───────────────────────────────────────────────

    [Fact]
    public void HtmlToMarkdown_ImplementsIExtractSlice()
    {
        var slice = new HtmlToMarkdownExtractSlice();
        Assert.IsAssignableFrom<IExtractSlice>(slice);
    }

    [Fact]
    public void LlmStub_ImplementsIExtractSlice()
    {
        var slice = new LlmStubExtractSlice();
        Assert.IsAssignableFrom<IExtractSlice>(slice);
    }

    // ── HTML detection logic ──────────────────────────────────────────────────

    /// <summary>
    /// Verifies that HTML content (starting with '&lt;') is detected as HTML
    /// and that HtmlToMarkdownExtractSlice converts it to Markdown (no raw tags).
    /// This simulates the pipeline extract stage pre-conversion behavior.
    /// </summary>
    [Fact]
    public async Task HtmlDetection_InputStartingWithAngleBracket_IsConvertedToMarkdown()
    {
        const string htmlInput = "<h1>Hello</h1><p>World</p>";

        // The pipeline logic: if IsHtml(input) → pre-convert with HtmlToMarkdownExtractSlice
        Assert.True(IsHtml(htmlInput), "Input starting with '<' should be detected as HTML");

        var converter = new HtmlToMarkdownExtractSlice();
        var converted = (await converter.ExecuteAsync(htmlInput)).Markdown;

        // The converted markdown should NOT contain raw HTML tags
        Assert.DoesNotContain("<h1>", converted);
        Assert.DoesNotContain("<p>", converted);
        // But should contain the text
        Assert.Contains("Hello", converted);
        Assert.Contains("World", converted);
    }

    [Fact]
    public async Task HtmlDetection_InputContainingHtmlTag_IsConvertedToMarkdown()
    {
        const string htmlInput = "<!DOCTYPE html><html><body><h1>Test</h1></body></html>";

        Assert.True(IsHtml(htmlInput), "Input containing '<html' should be detected as HTML");

        var converter = new HtmlToMarkdownExtractSlice();
        var converted = (await converter.ExecuteAsync(htmlInput)).Markdown;

        Assert.Contains("Test", converted);
        Assert.DoesNotContain("<html>", converted);
    }

    [Fact]
    public void HtmlDetection_PlainTextInput_IsNotDetectedAsHtml()
    {
        const string plainText = "This is plain text without any HTML tags.";
        Assert.False(IsHtml(plainText), "Plain text should not be detected as HTML");
    }

    [Fact]
    public void HtmlDetection_MarkdownInput_IsNotDetectedAsHtml()
    {
        const string markdownInput = "# Heading\n\nSome **bold** text.";
        Assert.False(IsHtml(markdownInput), "Markdown should not be detected as HTML");
    }

    /// <summary>
    /// Verifies that when <see cref="LlmStubExtractSlice"/> receives Markdown (pre-converted
    /// from HTML), it stores the Markdown content (not raw HTML) in the result.
    /// This mirrors the pipeline's HTML→Markdown→LLM flow using the stub to avoid network calls.
    /// </summary>
    [Fact]
    public async Task Pipeline_HtmlInput_IsPreConvertedToMarkdown_BeforeLlmStub()
    {
        const string htmlInput = "<h1>The Matrix</h1><p>A sci-fi film.</p>";

        // Step 1: detect HTML and pre-convert
        Assert.True(IsHtml(htmlInput));
        var converter = new HtmlToMarkdownExtractSlice();
        var markdown = (await converter.ExecuteAsync(htmlInput)).Markdown;

        // The markdown should NOT contain raw HTML
        Assert.DoesNotContain("<h1>", markdown);
        Assert.DoesNotContain("<p>", markdown);
        Assert.Contains("The Matrix", markdown);

        // Step 2: pass Markdown to the stub (simulating LlmExtractSlice)
        var stub = new LlmStubExtractSlice();
        var extractResult = await stub.ExecuteAsync(markdown);

        // The stub receives clean Markdown, not raw HTML
        Assert.NotNull(extractResult);
        Assert.Equal(markdown, extractResult.Markdown);
        Assert.DoesNotContain("<h1>", extractResult.Markdown);
    }

    /// <summary>Mirrors the IsHtml helper in Pipeline.cs.</summary>
    private static bool IsHtml(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return false;
        var trimmed = input.TrimStart();
        return trimmed.StartsWith('<') || trimmed.Contains("<html", StringComparison.OrdinalIgnoreCase);
    }
}
