using System.Collections.ObjectModel;
using AdCreativeTester.Helpers;
using AdCreativeTester.Models;
using AdCreativeTester.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;

namespace AdCreativeTester.ViewModels;

public partial class HistoryViewModel : ObservableObject
{
    private readonly HistoryService _historyService = new();
    private List<HistoryCardVm> _all = [];

    public ObservableCollection<HistoryCardVm> Items { get; } = new();

    public ObservableCollection<AgreementSparkVm> AgreementTrend { get; } = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _agreementRateText = "AI agreement rate: —";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrendVisibility))]
    private bool _hasTrend;

    public Visibility TrendVisibility => HasTrend ? Visibility.Visible : Visibility.Collapsed;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmptyVisibility))]
    private bool _isEmpty = true;

    public Visibility EmptyVisibility => IsEmpty ? Visibility.Visible : Visibility.Collapsed;

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    public async Task LoadAsync()
    {
        var index = await _historyService.LoadIndexAsync();
        _all.Clear();
        foreach (var item in index.Items.OrderByDescending(i => i.CreatedUtc))
        {
            BitmapImage? thumb = null;
            var record = await _historyService.LoadRecordAsync(item.Id);
            var first = record?.Creatives.FirstOrDefault();
            if (first is not null)
            {
                thumb = await _historyService.LoadThumbnailAsync(item.Id, first.ThumbnailFileName);
            }

            // Load up to 4 thumbs
            var thumbs = new List<BitmapImage>();
            if (record is not null)
            {
                foreach (var c in record.Creatives.Take(4))
                {
                    var t = await _historyService.LoadThumbnailAsync(item.Id, c.ThumbnailFileName);
                    if (t is not null)
                    {
                        thumbs.Add(t);
                    }
                }
            }

            _all.Add(new HistoryCardVm
            {
                Id = item.Id,
                CreatedLocal = item.CreatedUtc.ToLocalTime().ToString("g"),
                WinnerId = item.WinnerId,
                ModelUsed = item.ModelUsed,
                Labels = string.Join(", ", item.Labels),
                SearchBlob = item.SearchBlob ?? string.Empty,
                PrimaryThumb = thumb,
                Thumbs = thumbs,
                MatchText = item.AiMatchedRealWinner switch
                {
                    true => "Matched",
                    false => "Missed",
                    null => ""
                }
            });
        }

        ApplyFilter();
        await RefreshAgreementAsync();
    }

    private async Task RefreshAgreementAsync()
    {
        var (matched, logged, rate) = await _historyService.GetAgreementRateAsync();
        AgreementRateText = logged == 0
            ? "AI agreement rate: — (log real results on a past test)"
            : $"AI agreement rate: {rate:P0} ({matched}/{logged} logged, user-entered)";

        AgreementTrend.Clear();
        var points = await _historyService.GetAgreementTrendAsync(8);
        foreach (var p in points)
        {
            AgreementTrend.Add(new AgreementSparkVm
            {
                Label = p.Label,
                RatePercent = p.Logged == 0 ? 0 : p.Rate * 100,
                Caption = p.Logged == 0 ? $"{p.Label}: —" : $"{p.Label}: {p.Rate:P0} ({p.Matched}/{p.Logged})"
            });
        }

        HasTrend = AgreementTrend.Count > 0;
    }

    private void ApplyFilter()
    {
        Items.Clear();
        var q = SearchText?.Trim() ?? string.Empty;
        IEnumerable<HistoryCardVm> query = _all;
        if (!string.IsNullOrWhiteSpace(q))
        {
            query = _all.Where(i =>
                i.Labels.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.SearchBlob.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.WinnerId.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var item in query)
        {
            Items.Add(item);
        }

        IsEmpty = Items.Count == 0;
    }

    [RelayCommand]
    private void Open(HistoryCardVm? item)
    {
        if (item is null)
        {
            return;
        }

        AppNavigation.GoToResults(new ResultsNavigationArgs
        {
            Score = new ScoreResult(),
            Creatives = Array.Empty<CreativeDisplayItem>(),
            HistoryId = item.Id
        });
        // ResultsPage will detect HistoryId and reload full record.
    }

    [RelayCommand]
    private async Task DeleteAsync(HistoryCardVm? item)
    {
        if (item is null)
        {
            return;
        }

        await _historyService.DeleteAsync(item.Id);
        _all.RemoveAll(i => i.Id == item.Id);
        ApplyFilter();
        StatusMessage = "Deleted.";
        await RefreshAgreementAsync();
    }
}

public sealed class AgreementSparkVm
{
    public string Label { get; init; } = string.Empty;

    public double RatePercent { get; init; }

    public string Caption { get; init; } = string.Empty;
}

public sealed class HistoryCardVm
{
    public string Id { get; init; } = string.Empty;

    public string CreatedLocal { get; init; } = string.Empty;

    public string WinnerId { get; init; } = string.Empty;

    public string ModelUsed { get; init; } = string.Empty;

    public string Labels { get; init; } = string.Empty;

    public string SearchBlob { get; init; } = string.Empty;

    public BitmapImage? PrimaryThumb { get; init; }

    public List<BitmapImage> Thumbs { get; init; } = [];

    public string MatchText { get; init; } = string.Empty;
}
