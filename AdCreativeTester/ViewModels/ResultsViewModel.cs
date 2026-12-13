using System.Collections.ObjectModel;
using AdCreativeTester.Helpers;
using AdCreativeTester.Models;
using AdCreativeTester.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;

namespace AdCreativeTester.ViewModels;

public partial class ResultsViewModel : ObservableObject
{
    private readonly HistoryService _historyService = new();
    private readonly PdfExportService _pdfExport = new();

    public ObservableCollection<RankedCreativeVm> RankedCreatives { get; } = new();

    public ObservableCollection<MetricCompareRowVm> ComparisonRows { get; } = new();

    [ObservableProperty]
    private string _winnerReason = string.Empty;

    [ObservableProperty]
    private string _winnerHeadline = string.Empty;

    [ObservableProperty]
    private string _confidence = string.Empty;

    [ObservableProperty]
    private string _caveat = string.Empty;

    [ObservableProperty]
    private string _modelUsed = string.Empty;

    [ObservableProperty]
    private string? _historyId;

    [ObservableProperty]
    private string? _promptNotes;

    [ObservableProperty]
    private string _platformName = "Meta feed";

    [ObservableProperty]
    private string? _blindVoteLine;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private RankedCreativeVm? _expanded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RealResultsVisibility))]
    private bool _showRealResultsEditor;

    public Visibility RealResultsVisibility => ShowRealResultsEditor ? Visibility.Visible : Visibility.Collapsed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ComparisonVisibility))]
    private bool _hasComparison;

    public Visibility ComparisonVisibility => HasComparison ? Visibility.Visible : Visibility.Collapsed;

    [ObservableProperty]
    private string _aiMatchLabel = string.Empty;

    [ObservableProperty]
    private string _comparisonCaption = "Criteria comparison (AI estimate, 0–10)";

    public const string Disclaimer =
        "AI estimate based on creative best practices. Not measured ad performance. Confirm with a small A/B test.";

    public string DisclaimerText => Disclaimer;

    public string SummaryMetaLine => $"Confidence: {Confidence} · Model: {ModelUsed}";

    public string ContextLine
    {
        get
        {
            var parts = new List<string> { $"Pack: {PlatformName}" };
            if (!string.IsNullOrWhiteSpace(PromptNotes))
            {
                parts.Add($"Notes: {PromptNotes}");
            }

            if (!string.IsNullOrWhiteSpace(BlindVoteLine))
            {
                parts.Add(BlindVoteLine!);
            }

            return string.Join(" · ", parts);
        }
    }

    partial void OnConfidenceChanged(string value) => OnPropertyChanged(nameof(SummaryMetaLine));

    partial void OnModelUsedChanged(string value) => OnPropertyChanged(nameof(SummaryMetaLine));

    partial void OnPlatformNameChanged(string value) => OnPropertyChanged(nameof(ContextLine));

    partial void OnPromptNotesChanged(string? value) => OnPropertyChanged(nameof(ContextLine));

    partial void OnBlindVoteLineChanged(string? value) => OnPropertyChanged(nameof(ContextLine));

    public void Load(ResultsNavigationArgs args)
    {
        RankedCreatives.Clear();
        ComparisonRows.Clear();
        HistoryId = args.HistoryId;
        Confidence = args.Score.Confidence;
        Caveat = args.Score.Caveat;
        ModelUsed = args.Score.ModelUsed;
        PromptNotes = args.PromptNotes;
        PlatformName = string.IsNullOrWhiteSpace(args.PlatformName) ? PlatformName : args.PlatformName!;
        BlindVoteLine = args.BlindVoteLine;
        ShowRealResultsEditor = !string.IsNullOrWhiteSpace(args.HistoryId);

        var ordered = args.Creatives.OrderBy(c => c.Rank).ToList();
        foreach (var c in ordered)
        {
            RankedCreatives.Add(new RankedCreativeVm(c, this));
        }

        // Ensure only one expanded; default to winner (or first).
        var winner = RankedCreatives.FirstOrDefault(c => c.IsWinner) ?? RankedCreatives.FirstOrDefault();
        foreach (var c in RankedCreatives)
        {
            c.IsExpanded = ReferenceEquals(c, winner);
        }

        Expanded = winner;
        BuildWinnerCopy(args.Score, ordered);
        BuildComparison(ordered);
        RefreshMatchLabel();
    }

    public async Task LoadFromHistoryAsync(string historyId)
    {
        var record = await _historyService.LoadRecordAsync(historyId);
        if (record is null)
        {
            StatusMessage = "Could not load that history item.";
            return;
        }

        var displays = new List<CreativeDisplayItem>();
        var rank = 0;
        foreach (var id in record.Score.Ranking)
        {
            rank++;
            var meta = record.Creatives.FirstOrDefault(c => c.Id == id);
            var score = record.Score.Creatives.FirstOrDefault(c => c.Id == id);
            record.Score.RuleChecksByCreativeId.TryGetValue(id, out var rule);
            var thumb = meta is null ? null : await _historyService.LoadThumbnailAsync(historyId, meta.ThumbnailFileName);
            var bytes = meta is null ? null : await _historyService.LoadThumbnailBytesAsync(historyId, meta.ThumbnailFileName);
            displays.Add(new CreativeDisplayItem
            {
                Id = id,
                Label = string.IsNullOrWhiteSpace(meta?.Label) ? $"Version {id}" : meta!.Label,
                Thumbnail = thumb,
                UploadJpegBytes = bytes,
                Score = score,
                RuleCheck = rule,
                IsWinner = rank == 1,
                Rank = rank
            });
        }

        foreach (var c in record.Creatives.Where(c => record.Score.Ranking.All(r => r != c.Id)))
        {
            rank++;
            var score = record.Score.Creatives.FirstOrDefault(s => s.Id == c.Id);
            record.Score.RuleChecksByCreativeId.TryGetValue(c.Id, out var rule);
            var thumb = await _historyService.LoadThumbnailAsync(historyId, c.ThumbnailFileName);
            var bytes = await _historyService.LoadThumbnailBytesAsync(historyId, c.ThumbnailFileName);
            displays.Add(new CreativeDisplayItem
            {
                Id = c.Id,
                Label = string.IsNullOrWhiteSpace(c.Label) ? $"Version {c.Id}" : c.Label,
                Thumbnail = thumb,
                UploadJpegBytes = bytes,
                Score = score,
                RuleCheck = rule,
                IsWinner = false,
                Rank = rank
            });
        }

        Load(new ResultsNavigationArgs
        {
            Score = record.Score,
            Creatives = displays,
            HistoryId = historyId
        });

        foreach (var vm in RankedCreatives)
        {
            if (record.RealCtrPercent.TryGetValue(vm.Id, out var ctr))
            {
                vm.RealCtrText = ctr?.ToString() ?? string.Empty;
            }

            if (record.RealCostPerResult.TryGetValue(vm.Id, out var cpr))
            {
                vm.RealCprText = cpr?.ToString() ?? string.Empty;
            }
        }

        RefreshMatchLabel(record.AiMatchedRealWinner);
    }

    private void BuildWinnerCopy(ScoreResult score, List<CreativeDisplayItem> ordered)
    {
        var winner = ordered.FirstOrDefault(c => c.IsWinner) ?? ordered.FirstOrDefault();
        var runnerUp = ordered.Skip(1).FirstOrDefault();
        if (winner is null)
        {
            WinnerHeadline = "Results";
            WinnerReason = score.WinnerReason;
            return;
        }

        var winLabel = DisplayName(winner);
        var topGap = FindTopAdvantage(winner, runnerUp);
        WinnerHeadline = topGap.Headline.Replace("{W}", winLabel);
        var detail = string.IsNullOrWhiteSpace(score.WinnerReason)
            ? topGap.Detail.Replace("{W}", winLabel).Replace("{R}", runnerUp is null ? "the others" : DisplayName(runnerUp))
            : score.WinnerReason;
        WinnerReason = $"{topGap.Detail.Replace("{W}", winLabel).Replace("{R}", runnerUp is null ? "the others" : DisplayName(runnerUp))} {detail}".Trim();
        if (!string.IsNullOrWhiteSpace(score.WinnerReason) &&
            !WinnerReason.Contains(score.WinnerReason, StringComparison.OrdinalIgnoreCase))
        {
            WinnerReason = $"{WinnerHeadline}: {score.WinnerReason}";
        }
    }

    private static (string Headline, string Detail) FindTopAdvantage(CreativeDisplayItem winner, CreativeDisplayItem? runnerUp)
    {
        var winCriteria = winner.Score?.Criteria ?? [];
        if (winCriteria.Count == 0)
        {
            return ("Best overall creative bet", "{W} leads on the combined checklist score.");
        }

        CriterionScore? best = null;
        double bestMargin = double.MinValue;
        foreach (var c in winCriteria)
        {
            var other = runnerUp?.Score?.Criteria?.FirstOrDefault(x =>
                string.Equals(x.Name, c.Name, StringComparison.OrdinalIgnoreCase));
            var margin = c.Score - (other?.Score ?? 0);
            if (margin > bestMargin)
            {
                bestMargin = margin;
                best = c;
            }
        }

        best ??= winCriteria.OrderByDescending(c => c.Score).First();
        var name = (best.Name ?? string.Empty).ToLowerInvariant();

        if (name.Contains("hook") || name.Contains("stopping"))
            return ("Stronger scroll-stopper", "{W} wins on hook / stopping power versus {R}.");
        if (name.Contains("focal") || name.Contains("focus"))
            return ("Clearer focal point", "{W} keeps one clear subject; {R} is busier.");
        if (name.Contains("product"))
            return ("Product shows up better", "{W} makes the product easier to spot than {R}.");
        if (name.Contains("text") || name.Contains("legib"))
            return ("More readable on a phone", "{W} keeps text legible at mobile size versus {R}.");
        if (name.Contains("offer") || name.Contains("value"))
            return ("Offer is clearer", "{W} communicates value faster than {R}.");
        if (name.Contains("call to action") || name.Contains("cta"))
            return ("Stronger call to action", "{W} has a clearer next step than {R}.");
        if (name.Contains("brand"))
            return ("Brand is more visible", "{W} carries brand cues more clearly than {R}.");
        if (name.Contains("contrast") || name.Contains("colour") || name.Contains("color"))
            return ("More colour pop", "{W} stands out with stronger contrast than {R}.");
        if (name.Contains("emotion") || name.Contains("human"))
            return ("More human / emotion", "{W} connects emotionally better than {R}.");
        if (name.Contains("platform") || name.Contains("aspect"))
            return ("Better platform fit", "{W} fits the feed format better than {R}.");

        return ($"Leads on {best.Name}", "{W} edges {R} on " + best.Name + ".");
    }

    private void BuildComparison(List<CreativeDisplayItem> ordered)
    {
        ComparisonRows.Clear();
        if (ordered.Count < 2)
        {
            HasComparison = false;
            return;
        }

        var left = ordered[0];
        var right = ordered[1];
        ComparisonCaption = $"Criteria comparison — {DisplayName(left)} vs {DisplayName(right)} (AI estimate, 0–10)";

        var names = (left.Score?.Criteria ?? [])
            .Select(c => c.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Concat((right.Score?.Criteria ?? []).Select(c => c.Name))
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (names.Count == 0)
        {
            // Fallback: overall only
            ComparisonRows.Add(new MetricCompareRowVm(
                "Overall (0–100 → scaled)",
                left.Score?.Overall / 10.0 ?? 0,
                right.Score?.Overall / 10.0 ?? 0,
                DisplayName(left),
                DisplayName(right)));
            HasComparison = true;
            return;
        }

        foreach (var name in names)
        {
            var a = left.Score?.Criteria?.FirstOrDefault(c =>
                string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))?.Score ?? 0;
            var b = right.Score?.Criteria?.FirstOrDefault(c =>
                string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))?.Score ?? 0;
            ComparisonRows.Add(new MetricCompareRowVm(name!, a, b, DisplayName(left), DisplayName(right)));
        }

        HasComparison = ComparisonRows.Count > 0;
    }

    private static string DisplayName(CreativeDisplayItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Label) || item.Label == item.Id)
        {
            return $"Version {item.Id}";
        }

        if (item.Label.Contains(item.Id, StringComparison.OrdinalIgnoreCase))
        {
            return item.Label;
        }

        return $"{item.Label}";
    }

    [RelayCommand]
    private void Expand(RankedCreativeVm? item)
    {
        if (item is null)
        {
            return;
        }

        var opening = !item.IsExpanded;
        foreach (var c in RankedCreatives)
        {
            c.IsExpanded = opening && ReferenceEquals(c, item);
        }

        Expanded = opening ? item : null;
    }

    [RelayCommand]
    private void TestAgain() => AppNavigation.GoToTest();

    [RelayCommand]
    private void CopySummary()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(WinnerHeadline);
        sb.AppendLine(WinnerReason);
        sb.AppendLine(SummaryMetaLine);
        if (!string.IsNullOrWhiteSpace(PromptNotes))
        {
            sb.AppendLine($"Notes: {PromptNotes}");
        }

        if (!string.IsNullOrWhiteSpace(BlindVoteLine))
        {
            sb.AppendLine(BlindVoteLine);
        }

        foreach (var c in RankedCreatives)
        {
            sb.AppendLine($"{c.TitleText} — overall {c.Overall} · rank #{c.Rank}");
            sb.AppendLine($"  Strengths: {c.StrengthsText}");
            sb.AppendLine($"  Fixes: {c.FixesText}");
        }

        sb.AppendLine(Disclaimer);
        var data = new Windows.ApplicationModel.DataTransfer.DataPackage();
        data.SetText(sb.ToString());
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
        StatusMessage = "Summary copied to clipboard.";
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        try
        {
            var pdf = _pdfExport.BuildOnePager(
                WinnerHeadline,
                WinnerReason,
                Confidence,
                Caveat,
                ModelUsed,
                PromptNotes,
                PlatformName,
                BlindVoteLine,
                RankedCreatives.ToList(),
                ComparisonRows.ToList());

            var picker = new Windows.Storage.Pickers.FileSavePicker();
            var hwnd = App.MainAppWindow is null
                ? IntPtr.Zero
                : WinRT.Interop.WindowNative.GetWindowHandle(App.MainAppWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
            picker.SuggestedFileName = $"AdCreativeTester-{DateTime.Now:yyyyMMdd-HHmm}";
            picker.FileTypeChoices.Add("PDF", [".pdf"]);
            var file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                StatusMessage = "PDF export cancelled.";
                return;
            }

            await Windows.Storage.FileIO.WriteBytesAsync(file, pdf);
            StatusMessage = $"PDF saved: {file.Name}";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task SaveRealResultsAsync()
    {
        if (string.IsNullOrWhiteSpace(HistoryId))
        {
            StatusMessage = "Save a scored test first to log real results.";
            return;
        }

        var record = await _historyService.LoadRecordAsync(HistoryId);
        if (record is null)
        {
            StatusMessage = "History record missing.";
            return;
        }

        record.RealCtrPercent.Clear();
        record.RealCostPerResult.Clear();
        string? bestId = null;
        double bestMetric = double.MinValue;

        foreach (var vm in RankedCreatives)
        {
            double? ctr = ParseOptional(vm.RealCtrText);
            double? cpr = ParseOptional(vm.RealCprText);
            record.RealCtrPercent[vm.Id] = ctr;
            record.RealCostPerResult[vm.Id] = cpr;

            if (ctr.HasValue)
            {
                if (ctr.Value > bestMetric)
                {
                    bestMetric = ctr.Value;
                    bestId = vm.Id;
                }
            }
            else if (cpr.HasValue)
            {
                var score = -cpr.Value;
                if (bestId is null || score > bestMetric)
                {
                    bestMetric = score;
                    bestId = vm.Id;
                }
            }
        }

        var aiWinner = record.Score.Ranking.FirstOrDefault();
        record.AiMatchedRealWinner = bestId is not null && aiWinner is not null &&
                                     string.Equals(bestId, aiWinner, StringComparison.OrdinalIgnoreCase);

        await _historyService.SaveRecordAsync(record);
        RefreshMatchLabel(record.AiMatchedRealWinner);
        StatusMessage = "Real results saved (user-entered).";
    }

    private void RefreshMatchLabel(bool? matched = null)
    {
        if (!ShowRealResultsEditor)
        {
            AiMatchLabel = string.Empty;
            return;
        }

        AiMatchLabel = matched switch
        {
            true => "AI pick matched real winner: Yes (user-entered)",
            false => "AI pick matched real winner: No (user-entered)",
            null => "AI pick matched real winner: — (log CTR or cost per result)"
        };
    }

    private static double? ParseOptional(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return double.TryParse(text.Trim(), out var v) ? v : null;
    }
}

public partial class RankedCreativeVm : ObservableObject
{
    public RankedCreativeVm(CreativeDisplayItem item, ResultsViewModel owner)
    {
        _ = owner;
        Id = string.IsNullOrWhiteSpace(item.Id) ? "?" : item.Id;
        Label = string.IsNullOrWhiteSpace(item.Label) ? $"Version {Id}" : item.Label;
        Thumbnail = item.Thumbnail;
        UploadJpegBytes = item.UploadJpegBytes;
        IsWinner = item.IsWinner;
        Rank = item.Rank;
        Overall = item.Score?.Overall ?? 0;
        Strengths = item.Score?.Strengths?.Take(2).ToList() ?? [];
        Fixes = item.Score?.Fixes?.Take(2).ToList() ?? [];
        Criteria = item.Score?.Criteria?.ToList() ?? [];
        RuleAspect = item.RuleCheck?.AspectFit ?? string.Empty;
        RuleResolution = item.RuleCheck?.Resolution ?? string.Empty;
        RuleBrightness = item.RuleCheck?.BrightnessContrast ?? string.Empty;
        IsExpanded = false;
    }

    public string Id { get; }
    public string Label { get; }
    public string TitleText =>
        Label.StartsWith("Version ", StringComparison.OrdinalIgnoreCase) ? Label : $"Version {Id} — {Label}";
    public Microsoft.UI.Xaml.Media.Imaging.BitmapImage? Thumbnail { get; }
    public byte[]? UploadJpegBytes { get; }
    public bool IsWinner { get; }
    public int Rank { get; }
    public int Overall { get; }
    public string OverallText => Overall.ToString();
    public string RankText => Rank.ToString();
    public List<string> Strengths { get; }
    public List<string> Fixes { get; }
    public List<CriterionScore> Criteria { get; }
    public string RuleAspect { get; }
    public string RuleResolution { get; }
    public string RuleBrightness { get; }
    public string BadgeText => IsWinner ? "Best bet" : $"#{Rank}";
    public string StrengthsText => Strengths.Count == 0 ? "—" : string.Join("; ", Strengths);
    public string FixesText => Fixes.Count == 0 ? "—" : string.Join("; ", Fixes);
    public string OverallRankLine => $"Overall {OverallText} · Rank #{RankText}";
    public string StrengthsLine => $"Strengths: {StrengthsText}";
    public string FixesLine => $"Fixes: {FixesText}";
    public Visibility WinnerVisibility => IsWinner ? Visibility.Visible : Visibility.Collapsed;
    public Thickness WinnerBorder => IsWinner ? new Thickness(2) : new Thickness(1);
    public Visibility ExpandedVisibility => IsExpanded ? Visibility.Visible : Visibility.Collapsed;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ExpandedVisibility))] private bool _isExpanded;
    [ObservableProperty] private string _realCtrText = string.Empty;
    [ObservableProperty] private string _realCprText = string.Empty;
}

public sealed class MetricCompareRowVm
{
    public MetricCompareRowVm(string metricName, double scoreA, double scoreB, string labelA, string labelB)
    {
        MetricName = metricName;
        ScoreA = Math.Clamp(scoreA, 0, 10);
        ScoreB = Math.Clamp(scoreB, 0, 10);
        LabelA = labelA;
        LabelB = labelB;
        BestLabel = ScoreA > ScoreB + 0.05 ? $"{labelA} leads" :
            ScoreB > ScoreA + 0.05 ? $"{labelB} leads" : "Tie";
    }

    public string MetricName { get; }

    public double ScoreA { get; }

    public double ScoreB { get; }

    public string LabelA { get; }

    public string LabelB { get; }

    public string BestLabel { get; }

    public string ScoreAText => ScoreA.ToString("0.#");

    public string ScoreBText => ScoreB.ToString("0.#");
}
