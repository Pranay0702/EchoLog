using Journal.Models;
#if IOS || MACCATALYST
using System.Net;
using System.Text;
using CoreGraphics;
using Foundation;
using Markdig;
using UIKit;
#elif WINDOWS
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using QColors = QuestPDF.Helpers.Colors;
using QPageSizes = QuestPDF.Helpers.PageSizes;
#endif

namespace Journal.Services;

/// <summary>
/// Exports entries as a PDF. QuestPDF has no iOS, Mac Catalyst or Android build,
/// so Apple platforms render with UIKit and Android isn't supported.
/// </summary>
public sealed class PdfExportService
{
    public static bool IsSupported => !OperatingSystem.IsAndroid();

    public async Task<string> ExportAsync(IReadOnlyList<JournalEntry> entries, DateOnly from, DateOnly to)
    {
        var title = from == to ? $"EchoLog, {from:d MMM yyyy}" : $"EchoLog, {from:d MMM yyyy} to {to:d MMM yyyy}";
        var bytes = await MainThread.InvokeOnMainThreadAsync(() => BuildPdf(entries, title));

        var folder = Path.Combine(FileSystem.AppDataDirectory, "Exports");
        Directory.CreateDirectory(folder);

        var path = Path.Combine(folder, $"EchoLog_{from:yyyyMMdd}_{to:yyyyMMdd}.pdf");
        await File.WriteAllBytesAsync(path, bytes);
        return path;
    }

    public Task OpenAsync(string path) =>
        Launcher.Default.OpenAsync(new OpenFileRequest("EchoLog export", new ReadOnlyFile(path)));

#if IOS || MACCATALYST
    private static byte[] BuildPdf(IReadOnlyList<JournalEntry> entries, string title)
    {
        var renderer = new A4Renderer();
        renderer.AddPrintFormatter(new UIMarkupTextPrintFormatter(BuildHtml(entries, title)), 0);

        var data = new NSMutableData();
        UIGraphics.BeginPDFContext(data, renderer.PaperRect, null);
        var pages = renderer.NumberOfPages;
        renderer.PrepareForDrawingPages(new NSRange(0, pages));
        for (nint i = 0; i < pages; i++)
        {
            UIGraphics.BeginPDFPage();
            renderer.DrawPage(i, renderer.PaperRect);
        }
        UIGraphics.EndPDFContext();

        return data.ToArray();
    }

    private static string BuildHtml(IReadOnlyList<JournalEntry> entries, string title)
    {
        static string Encode(string? s) => WebUtility.HtmlEncode(s ?? "");

        var pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().DisableHtml().Build();
        var html = new StringBuilder("""
            <style>
            body { font: 11pt Georgia, serif; color: #1c1f1e; line-height: 1.5; }
            h1, h2, h3 { font-size: 12pt; }
            h1.doc { font-size: 20pt; } h2.entry { font-size: 14pt; margin: 24pt 0 2pt; }
            .meta { font: 9pt Helvetica, sans-serif; color: #5d6664; }
            </style>
            """);

        html.Append($"<h1 class='doc'>{Encode(title)}</h1>");
        foreach (var e in entries)
        {
            var moods = TextList.Format(TextList.Parse($"{e.PrimaryMood},{e.SecondaryMoods}"));
            var tags = string.IsNullOrWhiteSpace(e.Tags) ? "" : $" | Tags: {e.Tags}";
            html.Append($"<h2 class='entry'>{Encode(e.Title)}</h2>")
                .Append($"<div class='meta'>{Encode($"{e.Date:D} | Mood: {moods}{tags}")}</div>")
                .Append(Markdown.ToHtml(e.Content ?? "", pipeline));
        }

        return html.ToString();
    }

    private sealed class A4Renderer : UIPrintPageRenderer
    {
        public override CGRect PaperRect => new(0, 0, 595, 842);
        public override CGRect PrintableRect => new(48, 48, 499, 746);
    }
#elif WINDOWS
    private static byte[] BuildPdf(IReadOnlyList<JournalEntry> entries, string title)
    {
        // Free for non-commercial use under the community license.
        QuestPDF.Settings.License = LicenseType.Community;

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(QPageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(11));

                page.Header().Column(col =>
                {
                    col.Item().Text(title).FontSize(18).SemiBold();
                    col.Item().Text($"Exported: {DateTime.Now:g}").FontSize(9).FontColor(QColors.Grey.Darken2);
                    col.Item().LineHorizontal(1).LineColor(QColors.Grey.Lighten2);
                });

                page.Content().Column(col =>
                {
                    if (entries.Count == 0)
                    {
                        col.Item().Text("No entries in the selected date range.");
                        return;
                    }

                    foreach (var e in entries)
                    {
                        col.Item().Element(card =>
                        {
                            card.Border(1).BorderColor(QColors.Grey.Lighten2).Padding(12).Column(c =>
                            {
                                c.Item().Row(r =>
                                {
                                    r.RelativeItem().Text(e.Title ?? e.EntryDate.ToString("D")).SemiBold();
                                    r.ConstantItem(140).AlignRight().Text(e.EntryDate.ToString("yyyy-MM-dd")).FontColor(QColors.Grey.Darken2);
                                });

                                c.Item().Text($"Mood: {e.PrimaryMood}{(string.IsNullOrWhiteSpace(e.SecondaryMoods) ? "" : $" (+ {e.SecondaryMoods})")}")
                                    .FontSize(10).FontColor(QColors.Grey.Darken2);

                                if (!string.IsNullOrWhiteSpace(e.Tags))
                                {
                                    c.Item().Text($"Tags: {e.Tags}").FontSize(10).FontColor(QColors.Grey.Darken2);
                                }

                                c.Item().PaddingTop(6).Text((e.Content ?? string.Empty).Trim());
                            });
                        });

                        col.Item().PaddingBottom(8);
                    }
                });

                page.Footer()
                    .AlignCenter()
                    .Text(x =>
                    {
                        x.Span("Page ");
                        x.CurrentPageNumber();
                        x.Span(" / ");
                        x.TotalPages();
                    });
            });
        });

        return doc.GeneratePdf();
    }
#else
    private static byte[] BuildPdf(IReadOnlyList<JournalEntry> entries, string title) =>
        throw new PlatformNotSupportedException("PDF export isn't available on this device.");
#endif
}
