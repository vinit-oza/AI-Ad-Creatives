using AdCreativeTester.ViewModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AdCreativeTester.Services;

public sealed class PdfExportService
{
    static PdfExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] BuildOnePager(
        string winnerHeadline,
        string winnerReason,
        string confidence,
        string caveat,
        string modelUsed,
        string? promptNotes,
        string platformName,
        string? blindVoteLine,
        IReadOnlyList<RankedCreativeVm> creatives,
        IReadOnlyList<MetricCompareRowVm> comparison)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(36);
                page.Size(PageSizes.A4);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text("Ad Creative Tester — AI estimate one-pager").SemiBold().FontSize(16);
                    col.Item().Text("Not measured ad performance. Confirm with a small A/B test.")
                        .FontSize(8).FontColor(Colors.Grey.Darken2);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Text(winnerHeadline).SemiBold().FontSize(13);
                    col.Item().Text(winnerReason);
                    col.Item().Text($"Confidence: {confidence}  ·  Model: {modelUsed}  ·  Pack: {platformName}");
                    if (!string.IsNullOrWhiteSpace(promptNotes))
                    {
                        col.Item().Text($"Prompt notes: {promptNotes}");
                    }

                    if (!string.IsNullOrWhiteSpace(blindVoteLine))
                    {
                        col.Item().Text(blindVoteLine!);
                    }

                    if (!string.IsNullOrWhiteSpace(caveat))
                    {
                        col.Item().Text($"Caveat: {caveat}").Italic();
                    }

                    col.Item().PaddingTop(6).Text("Ranked creatives").SemiBold().FontSize(12);
                    foreach (var c in creatives)
                    {
                        col.Item().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(card =>
                        {
                            card.Item().Text(
                                $"{c.TitleText}  ·  Overall {c.Overall}  ·  Rank #{c.Rank}" +
                                (c.IsWinner ? "  ·  Best bet" : "")).SemiBold();
                            if (c.UploadJpegBytes is { Length: > 0 } jpeg)
                            {
                                try
                                {
                                    card.Item().Height(90).Image(jpeg).FitArea();
                                }
                                catch
                                {
                                    // skip undecodable embed
                                }
                            }

                            card.Item().Text($"Strengths: {c.StrengthsText}");
                            card.Item().Text($"Fixes: {c.FixesText}");
                            foreach (var crit in c.Criteria.Take(10))
                            {
                                card.Item().Text($"• {crit.Name}: {crit.Score:0.#}/10 — {crit.Reason}").FontSize(8);
                            }
                        });
                    }

                    if (comparison.Count > 0)
                    {
                        col.Item().PaddingTop(8).Text("Criteria comparison graph").SemiBold().FontSize(12);
                        foreach (var row in comparison)
                        {
                            col.Item().Text($"{row.MetricName} — {row.BestLabel}").FontSize(9);
                            col.Item().Row(r =>
                            {
                                var a = Math.Max(0.01f, (float)(row.ScoreA / 10.0));
                                var b = Math.Max(0.01f, (float)((10 - row.ScoreA) / 10.0));
                                r.RelativeItem(a).Height(7).Background(Colors.Teal.Medium);
                                r.RelativeItem(b).Height(7).Background(Colors.Grey.Lighten3);
                            });
                            col.Item().Text($"{row.LabelA}: {row.ScoreAText}").FontSize(8);
                            col.Item().Row(r =>
                            {
                                var a = Math.Max(0.01f, (float)(row.ScoreB / 10.0));
                                var b = Math.Max(0.01f, (float)((10 - row.ScoreB) / 10.0));
                                r.RelativeItem(a).Height(7).Background(Colors.Orange.Medium);
                                r.RelativeItem(b).Height(7).Background(Colors.Grey.Lighten3);
                            });
                            col.Item().PaddingBottom(4).Text($"{row.LabelB}: {row.ScoreBText}").FontSize(8);
                        }
                    }
                });

                page.Footer().AlignCenter()
                    .Text($"PDF only · generated {DateTime.Now:g} · no CSV export").FontSize(8);
            });
        }).GeneratePdf();
    }
}
