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
}
