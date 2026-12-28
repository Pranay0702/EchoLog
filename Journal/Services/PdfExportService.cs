using Journal.Models;
#if IOS || MACCATALYST || ANDROID
using System.Net;
using System.Text;
using Markdig;
#endif
#if IOS || MACCATALYST
using CoreGraphics;
using Foundation;
using UIKit;
#elif ANDROID
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Graphics.Pdf;
using Android.Text;
#elif WINDOWS
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using QColors = QuestPDF.Helpers.Colors;
using QPageSizes = QuestPDF.Helpers.PageSizes;
#endif

namespace Journal.Services;

/// <summary>
/// Creates a PDF of entries and their photos. QuestPDF only runs on Windows here,
/// so Apple and Android devices lay out HTML with their own PDF tools.
/// </summary>
public sealed class PdfExportService
{
    public static string FileName(DateOnly from, DateOnly to) =>
        from == to ? $"EchoLog {from:yyyy-MM-dd}.pdf" : $"EchoLog {from:yyyy-MM-dd} to {to:yyyy-MM-dd}.pdf";

    public Task<byte[]> CreateAsync(IReadOnlyList<JournalEntry> entries, ILookup<DateOnly, byte[]> photos, DateOnly from, DateOnly to)
    {
        var title = from == to ? $"EchoLog, {from:d MMM yyyy}" : $"EchoLog, {from:d MMM yyyy} to {to:d MMM yyyy}";
        return MainThread.InvokeOnMainThreadAsync(() => BuildPdf(entries, photos, title));
    }

#if IOS || MACCATALYST || ANDROID
    // A4 in points
    private const int PageWidth = 595, PageHeight = 842, Margin = 48;
    private const int TextWidth = PageWidth - 2 * Margin, TextHeight = PageHeight - 2 * Margin;
    private const int MaxPhotoHeight = 320;

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().DisableHtml().Build();

    private static string Encode(string? s) => WebUtility.HtmlEncode(s ?? "");

    private static string EntryHtml(JournalEntry e)
    {
        var moods = TextList.Format(TextList.Parse($"{e.PrimaryMood},{e.SecondaryMoods}"));
        var tags = string.IsNullOrWhiteSpace(e.Tags) ? "" : $" | Tags: {e.Tags}";
        return $"<h2 class='entry'>{Encode(e.Title)}</h2><p class='meta'><small>{Encode($"{e.Date:D} | Mood: {moods}{tags}")}</small></p>"
            + Markdown.ToHtml(e.Content ?? "", Pipeline);
    }

    // Fits a photo in the text area without enlarging it.
    private static (float Width, float Height) Fit(double width, double height)
    {
        var scale = Math.Min(1, Math.Min(TextWidth / width, MaxPhotoHeight / height));
        return ((float)(width * scale), (float)(height * scale));
    }
#endif

#if IOS || MACCATALYST
    private const string Style = """
        <style>
        body { font: 11px Georgia, serif; color: #1c1f1e; line-height: 1.5; }
        h1, h2, h3 { font-size: 12px; }
        h1.doc { font-size: 20px; } h2.entry { font-size: 14px; margin: 18px 0 2px; }
        .meta { font: 11px Helvetica, sans-serif; color: #5d6664; margin: 0 0 8px; }
        </style>
        """;

    private static byte[] BuildPdf(IReadOnlyList<JournalEntry> entries, ILookup<DateOnly, byte[]> photos, string title)
    {
        using var text = new NSTextStorage();
        text.Append(FromHtml($"<h1 class='doc'>{Encode(title)}</h1>"));
        foreach (var e in entries)
        {
            text.Append(FromHtml(EntryHtml(e)));
            foreach (var photo in photos[e.Date])
            {
                if (UIImage.LoadFromData(NSData.FromArray(photo)) is not { } image)
                    continue;
                var (width, height) = Fit(image.Size.Width, image.Size.Height);
                text.Append(NSAttributedString.FromAttachment(new NSTextAttachment { Image = image, Bounds = new CGRect(0, 0, width, height) }));
                text.Append(new NSAttributedString("\n\n"));
            }
        }

        // One text container per page. The text flows from each to the next.
        using var layout = new NSLayoutManager();
        text.AddLayoutManager(layout);
        var data = new NSMutableData();
        UIGraphics.BeginPDFContext(data, new CGRect(0, 0, PageWidth, PageHeight), null);
        for (nint next = 0; next < (nint)layout.NumberOfGlyphs;)
        {
            var page = new NSTextContainer(new CGSize(TextWidth, TextHeight)) { LineFragmentPadding = 0 };
            layout.AddTextContainer(page);
            var glyphs = layout.GetGlyphRange(page);
            if (glyphs.Length == 0)
                break;
            UIGraphics.BeginPDFPage();
            layout.DrawBackground(glyphs, new CGPoint(Margin, Margin));
            layout.DrawGlyphs(glyphs, new CGPoint(Margin, Margin));
            next = glyphs.Location + glyphs.Length;
        }
        UIGraphics.EndPDFContext();
        return data.ToArray();
    }

    private static NSAttributedString FromHtml(string html)
    {
        var options = new NSAttributedStringDocumentAttributes { DocumentType = NSDocumentType.HTML, CharacterEncoding = NSStringEncoding.UTF8 };
        return NSAttributedString.Create(NSData.FromString(Style + html), options, out _, out var error)
            ?? throw new NSErrorException(error!);
    }
#elif ANDROID
    private static byte[] BuildPdf(IReadOnlyList<JournalEntry> entries, ILookup<DateOnly, byte[]> photos, string title)
    {
        // Photos are looked up by their number while the HTML is read.
        var images = new List<byte[]>();
        var html = new StringBuilder($"<h1>{Encode(title)}</h1>");
        foreach (var e in entries)
        {
            html.Append(EntryHtml(e));
            foreach (var photo in photos[e.Date])
            {
                html.Append($"<p><img src='{images.Count}'></p>");
                images.Add(photo);
            }
        }

        using var text = Html.FromHtml(html.ToString(), FromHtmlOptions.ModeLegacy, new PhotoSource(images), null)!;
        using var paint = new TextPaint(PaintFlags.AntiAlias) { TextSize = 11, Color = Android.Graphics.Color.Rgb(28, 31, 30) };
        paint.SetTypeface(Typeface.Serif);
        using var layout = StaticLayout.Builder.Obtain(text, 0, text.Length(), paint, TextWidth)!.SetLineSpacing(3, 1)!.Build()!;

        using var pdf = new PdfDocument();
        for (int line = 0, number = 1; line < layout.LineCount; number++)
        {
            var top = layout.GetLineTop(line);
            var end = line + 1;
            while (end < layout.LineCount && layout.GetLineBottom(end) - top <= TextHeight)
                end++;

            var page = pdf.StartPage(new PdfDocument.PageInfo.Builder(PageWidth, PageHeight, number).Create())!;
            var canvas = page.Canvas!;
            canvas.Translate(Margin, Margin - top);
            canvas.ClipRect(0, top, TextWidth, layout.GetLineBottom(end - 1));
            layout.Draw(canvas);
            pdf.FinishPage(page);
            line = end;
        }

        using var output = new MemoryStream();
        pdf.WriteTo(output);
        pdf.Close();
        return output.ToArray();
    }

    private sealed class PhotoSource(List<byte[]> images) : Java.Lang.Object, Html.IImageGetter
    {
        public Drawable? GetDrawable(string? source)
        {
            if (!int.TryParse(source, out var index) || index < 0 || index >= images.Count
                || BitmapFactory.DecodeByteArray(images[index], 0, images[index].Length) is not { } bitmap)
                return new ColorDrawable();
            var (width, height) = Fit(bitmap.Width, bitmap.Height);
            var drawable = new BitmapDrawable(Android.App.Application.Context.Resources, bitmap);
            drawable.SetBounds(0, 0, (int)width, (int)height);
            return drawable;
        }
    }
#elif WINDOWS
    private static byte[] BuildPdf(IReadOnlyList<JournalEntry> entries, ILookup<DateOnly, byte[]> photos, string title)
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

                                foreach (var photo in photos[e.Date])
                                    c.Item().PaddingTop(8).MaxHeight(320).AlignLeft().Image(photo).FitArea();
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
    private static byte[] BuildPdf(IReadOnlyList<JournalEntry> entries, ILookup<DateOnly, byte[]> photos, string title) =>
        throw new PlatformNotSupportedException("PDF export isn't available on this device.");
#endif
}
