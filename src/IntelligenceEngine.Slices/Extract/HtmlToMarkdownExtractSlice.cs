using HtmlAgilityPack;
using IntelligenceEngine.Core.Registry;

namespace IntelligenceEngine.Slices.Extract;

/// <summary>
/// Strips HTML tags and converts the content to Markdown using HtmlAgilityPack.
/// Provider name: "html-to-markdown".
/// </summary>
[SlicePlugin("html-to-markdown", DisplayName = "HTML to Markdown Extract")]
public sealed class HtmlToMarkdownExtractSlice : IExtractSlice
{
    /// <inheritdoc/>
    public Task<ExtractResult> ExecuteAsync(string input, CancellationToken cancellationToken = default)
    {
        var markdown = ConvertHtmlToMarkdown(input);
        var result = new ExtractResult { Markdown = markdown };
        return Task.FromResult(result);
    }

    private static string ConvertHtmlToMarkdown(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        var sb = new System.Text.StringBuilder();
        ConvertNode(doc.DocumentNode, sb);
        return sb.ToString().Trim();
    }

    private static void ConvertNode(HtmlNode node, System.Text.StringBuilder sb)
    {
        if (node.NodeType == HtmlNodeType.Text)
        {
            var text = HtmlEntity.DeEntitize(node.InnerText);
            if (!string.IsNullOrWhiteSpace(text))
                sb.Append(text);
            return;
        }

        if (node.NodeType != HtmlNodeType.Element)
        {
            foreach (var child in node.ChildNodes)
                ConvertNode(child, sb);
            return;
        }

        switch (node.Name.ToLowerInvariant())
        {
            case "h1":
                sb.Append("\n# ");
                ConvertChildren(node, sb);
                sb.AppendLine();
                break;
            case "h2":
                sb.Append("\n## ");
                ConvertChildren(node, sb);
                sb.AppendLine();
                break;
            case "h3":
                sb.Append("\n### ");
                ConvertChildren(node, sb);
                sb.AppendLine();
                break;
            case "h4":
                sb.Append("\n#### ");
                ConvertChildren(node, sb);
                sb.AppendLine();
                break;
            case "h5":
                sb.Append("\n##### ");
                ConvertChildren(node, sb);
                sb.AppendLine();
                break;
            case "h6":
                sb.Append("\n###### ");
                ConvertChildren(node, sb);
                sb.AppendLine();
                break;
            case "p":
                sb.AppendLine();
                ConvertChildren(node, sb);
                sb.AppendLine();
                break;
            case "br":
                sb.AppendLine();
                break;
            case "strong":
            case "b":
                sb.Append("**");
                ConvertChildren(node, sb);
                sb.Append("**");
                break;
            case "em":
            case "i":
                sb.Append("*");
                ConvertChildren(node, sb);
                sb.Append("*");
                break;
            case "code":
                sb.Append("`");
                ConvertChildren(node, sb);
                sb.Append("`");
                break;
            case "pre":
                sb.AppendLine("\n```");
                ConvertChildren(node, sb);
                sb.AppendLine("```");
                break;
            case "a":
                var href = node.GetAttributeValue("href", "");
                sb.Append("[");
                ConvertChildren(node, sb);
                sb.Append($"]({href})");
                break;
            case "ul":
                sb.AppendLine();
                foreach (var li in node.ChildNodes)
                {
                    if (li.Name.Equals("li", StringComparison.OrdinalIgnoreCase))
                    {
                        sb.Append("- ");
                        ConvertChildren(li, sb);
                        sb.AppendLine();
                    }
                }
                break;
            case "ol":
                sb.AppendLine();
                int index = 1;
                foreach (var li in node.ChildNodes)
                {
                    if (li.Name.Equals("li", StringComparison.OrdinalIgnoreCase))
                    {
                        sb.Append($"{index}. ");
                        ConvertChildren(li, sb);
                        sb.AppendLine();
                        index++;
                    }
                }
                break;
            case "script":
            case "style":
                // skip
                break;
            default:
                ConvertChildren(node, sb);
                break;
        }
    }

    private static void ConvertChildren(HtmlNode node, System.Text.StringBuilder sb)
    {
        foreach (var child in node.ChildNodes)
            ConvertNode(child, sb);
    }
}
