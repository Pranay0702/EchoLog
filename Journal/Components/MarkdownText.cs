using Markdig;
using Microsoft.AspNetCore.Components;

namespace Journal.Components;

public static class MarkdownText
{
    // Raw HTML in entries is shown as text, never run.
    private static readonly MarkdownPipeline Pipeline =
        new MarkdownPipelineBuilder().UseAdvancedExtensions().DisableHtml().Build();

    public static MarkupString ToHtml(string? text) => new(Markdown.ToHtml(text ?? "", Pipeline));

    /// <summary>The text without Markdown symbols, for summaries and lists.</summary>
    public static string ToPlain(string? text) => Markdown.ToPlainText(text ?? "", Pipeline).Trim();
}
