using Journal.Models;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;
using QuestPDF.Fluent;
using QColors = QuestPDF.Helpers.Colors;
using QPageSizes = QuestPDF.Helpers.PageSizes;
using QuestPDF.Infrastructure;

namespace Journal.Services;

public sealed class PdfExportService
{
    public PdfExportService()
    {
        // QuestPDF is free for non-commercial and has a community license.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] BuildEntriesPdf(IReadOnlyList<JournalEntry> entries, string title)
    {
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

                    foreach (var e in entries.OrderBy(x => x.EntryDate))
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

    public async Task<string> ExportEntriesToAppStorageAsync(
        IReadOnlyList<JournalEntry> entries,
        DateOnly from,
        DateOnly to)
    {
        var title = $"Journal Export ({from:yyyy-MM-dd} to {to:yyyy-MM-dd})";
        var bytes = BuildEntriesPdf(entries, title);

        var exportsDir = Path.Combine(FileSystem.AppDataDirectory, "Exports");
        Directory.CreateDirectory(exportsDir);

        var fileName = $"Journal_{from:yyyyMMdd}_{to:yyyyMMdd}.pdf";
        var path = Path.Combine(exportsDir, fileName);

        await File.WriteAllBytesAsync(path, bytes);
        return path;
    }

    public async Task TryOpenAsync(string filePath)
    {
        try
        {
            await Launcher.Default.OpenAsync(new OpenFileRequest("Journal Export", new ReadOnlyFile(filePath)));
        }
        catch
        {
            // Ignore if platform can't open it; user still has the saved path.
        }
    }
}