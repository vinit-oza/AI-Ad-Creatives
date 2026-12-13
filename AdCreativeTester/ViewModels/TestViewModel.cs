using System.Collections.ObjectModel;
using AdCreativeTester.Helpers;
using AdCreativeTester.Models;
using AdCreativeTester.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AdCreativeTester.ViewModels;

public partial class TestViewModel : ObservableObject
{
    private readonly ImageService _imageService = new();
    private readonly SettingsService _settingsService = new();
    private readonly ScoringService _scoringService;
    private readonly HistoryService _historyService = new();
    private readonly BrandKitService _brandKitService = new();
    private readonly CompetitorService _competitorService = new();
    private readonly VideoFrameService _videoFrameService = new();
    private CancellationTokenSource? _scoreCts;
    private static readonly string[] DefaultLabels = ["A", "B", "C", "D"];

    public TestViewModel()
    {
        _scoringService = new ScoringService(_settingsService);
        var kit = _brandKitService.Load();
        BrandPrimaryHex = kit.PrimaryHex;
        BrandSecondaryHex = kit.SecondaryHex;
        BrandAccentHex = kit.AccentHex;
        BrandNotes = kit.Notes;
        BrandStatus = string.IsNullOrWhiteSpace(kit.LogoFileName) ? "No logo yet" : $"Logo: {kit.LogoFileName}";
    }

    public ObservableCollection<AdImageItem> Images { get; } = new();

    public ObservableCollection<string> PlatformOptions { get; } =
    [
        PlatformPackCatalog.DisplayName(PlatformPack.MetaFeed),
        PlatformPackCatalog.DisplayName(PlatformPack.MetaStoriesReels),
        PlatformPackCatalog.DisplayName(PlatformPack.YouTubeThumbnail)
    ];

    public ScoreResult? LastScoreResult { get; private set; }

    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BusyVisibility))] private bool _isBusy;
    [ObservableProperty] private bool _canScore;
    [ObservableProperty] private bool _canCancel;
    [ObservableProperty] private string _promptNotes = string.Empty;
    [ObservableProperty] private string _selectedPlatformName = PlatformPackCatalog.DisplayName(PlatformPack.MetaFeed);
    [ObservableProperty] private string _competitorUrl = string.Empty;
    [ObservableProperty] private string _competitorStatus = "No competitor fetched";
    [ObservableProperty] private string _brandPrimaryHex = "#0F766E";
    [ObservableProperty] private string _brandSecondaryHex = "#134E4A";
    [ObservableProperty] private string _brandAccentHex = "#F59E0B";
    [ObservableProperty] private string _brandNotes = string.Empty;
    [ObservableProperty] private string _brandStatus = "No logo yet";
    [ObservableProperty] private bool _blindVoteEnabled;
    [ObservableProperty] private string? _blindVotePickId;
    [ObservableProperty] private bool _scoresRevealed;

    private CompetitorSnapshot? _competitor;

    public Microsoft.UI.Xaml.Visibility BusyVisibility =>
        IsBusy ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;

    partial void OnCanScoreChanged(bool value) => ScoreCommand.NotifyCanExecuteChanged();
    partial void OnIsBusyChanged(bool value)
    {
        ScoreCommand.NotifyCanExecuteChanged();
        CanCancel = value;
        CancelScoreCommand.NotifyCanExecuteChanged();
    }

    public async Task AddFilesAsync(IEnumerable<string> paths)
    {
        StatusMessage = null;
        var list = paths.ToList();
        if (list.Count == 0) return;

        IsBusy = true;
        try
        {
            foreach (var path in list)
            {
                if (Images.Count >= 4)
                {
                    StatusMessage = "You can add at most 4 creatives (images or video frames).";
                    break;
                }

                try
                {
                    var ext = Path.GetExtension(path);
                    if (VideoFrameService.AllowedExtensions.Contains(ext))
                    {
                        var remaining = 4 - Images.Count;
                        var frames = await _videoFrameService.ExtractFirstThreeSecondsAsync(path);
                        foreach (var frame in frames.Take(remaining))
                        {
                            if (string.IsNullOrWhiteSpace(frame.Label) || !frame.Label.StartsWith("Version"))
                            {
                                frame.Label = $"Version {DefaultLabels[Images.Count]} · {frame.Label}";
                            }

                            Images.Add(frame);
                        }

                        StatusMessage = $"Extracted {Math.Min(frames.Count, remaining)} frames from first ~3s of video.";
                    }
                    else
                    {
                        var item = await _imageService.LoadAsync(path);
                        if (string.IsNullOrWhiteSpace(item.Label))
                        {
                            item.Label = $"Version {DefaultLabels[Images.Count]}";
                        }

                        Images.Add(item);
                    }
                }
                catch (Exception ex)
                {
                    StatusMessage = ex.Message;
                }
            }
        }
        finally
        {
            IsBusy = false;
            RefreshCanScore();
            ResetBlindVote();
        }
    }

    [RelayCommand]
    private void RemoveImage(AdImageItem? item)
    {
        if (item is null) return;
        item.UploadJpegBytes = null;
        item.Thumbnail = null;
        Images.Remove(item);
        StatusMessage = null;
        RefreshCanScore();
        ResetBlindVote();
    }

    [RelayCommand]
    private void SaveBrandKit()
    {
        var kit = _brandKitService.Load();
        kit.PrimaryHex = BrandPrimaryHex.Trim();
        kit.SecondaryHex = BrandSecondaryHex.Trim();
        kit.AccentHex = BrandAccentHex.Trim();
        kit.Notes = BrandNotes.Trim();
        _brandKitService.Save(kit);
        BrandStatus = string.IsNullOrWhiteSpace(kit.LogoFileName)
            ? "Colours saved (no logo)"
            : $"Saved · Logo: {kit.LogoFileName}";
    }

    public async Task AddBrandLogoAsync(string path)
    {
        try
        {
            await _brandKitService.SetLogoFromFileAsync(path);
            var kit = _brandKitService.Load();
            BrandStatus = $"Logo: {kit.LogoFileName}";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task FetchCompetitorAsync()
    {
        IsBusy = true;
        try
        {
            _competitor = await _competitorService.FetchAsync(CompetitorUrl);
            CompetitorStatus = $"Fetched: {_competitor.Title}".Trim();
            if (_competitor.Title.Length > 80)
            {
                CompetitorStatus = CompetitorStatus[..80] + "…";
            }
        }
        catch (Exception ex)
        {
            _competitor = null;
            CompetitorStatus = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CastBlindVote(string? id)
    {
        if (!BlindVoteEnabled || string.IsNullOrWhiteSpace(id)) return;
        BlindVotePickId = id;
        StatusMessage = $"Blind vote locked: Version {id}. Score to reveal AI ranking.";
    }

    private bool CanExecuteScore() => CanScore && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanExecuteScore))]
    private async Task ScoreAsync()
    {
        if (BlindVoteEnabled && string.IsNullOrWhiteSpace(BlindVotePickId))
        {
            StatusMessage = "Cast a blind vote first (pick A–D), then score.";
            return;
        }

        _scoreCts?.Cancel();
        _scoreCts = new CancellationTokenSource();
        var token = _scoreCts.Token;

        IsBusy = true;
        StatusMessage = $"Reviewing {Images.Count} creatives…";
        try
        {
            var images = Images.ToList();
            var pack = ResolvePack(SelectedPlatformName);
            var brand = _brandKitService.Load();
            var context = new ScoreRequestContext
            {
                PromptNotes = PromptNotes,
                Platform = pack,
                BrandKit = brand,
                BrandLogoJpeg = await _brandKitService.LoadLogoJpegAsync(),
                Competitor = _competitor,
                BlindVoteWinnerId = BlindVoteEnabled ? BlindVotePickId : null
            };

            var result = await _scoringService.ScoreAsync(images, token, context);
            token.ThrowIfCancellationRequested();
            LastScoreResult = result;
            ScoresRevealed = true;

            var record = await _historyService.SaveTestAsync(result, images, token);

            var displays = new List<CreativeDisplayItem>();
            var rank = 0;
            foreach (var id in result.Ranking)
            {
                rank++;
                var index = id.Length == 1 && id[0] >= 'A' && id[0] <= 'D' ? id[0] - 'A' : -1;
                AdImageItem? img = index >= 0 && index < images.Count ? images[index] : null;
                var score = result.Creatives.FirstOrDefault(c => c.Id == id);
                result.RuleChecksByCreativeId.TryGetValue(id, out var rule);
                var label = string.IsNullOrWhiteSpace(img?.Label) ? $"Version {id}" : img!.Label;
                displays.Add(new CreativeDisplayItem
                {
                    Id = id,
                    Label = label,
                    Thumbnail = img?.Thumbnail,
                    UploadJpegBytes = img?.UploadJpegBytes,
                    Score = score,
                    RuleCheck = rule,
                    IsWinner = rank == 1,
                    Rank = rank
                });
            }

            string? blindLine = null;
            if (BlindVoteEnabled && !string.IsNullOrWhiteSpace(BlindVotePickId))
            {
                var ai = result.Ranking.FirstOrDefault();
                var match = string.Equals(ai, BlindVotePickId, StringComparison.OrdinalIgnoreCase);
                blindLine = match
                    ? $"Blind vote matched AI winner ({BlindVotePickId})."
                    : $"Blind vote picked {BlindVotePickId}; AI ranked {ai} first.";
            }

            AppNavigation.GoToResults(new ResultsNavigationArgs
            {
                Score = result,
                Creatives = displays,
                HistoryId = record.Id,
                PromptNotes = PromptNotes,
                PlatformName = PlatformPackCatalog.DisplayName(pack),
                BlindVoteLine = blindLine
            });
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Scoring cancelled.";
            LastScoreResult = null;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            LastScoreResult = null;
        }
        finally
        {
            IsBusy = false;
            RefreshCanScore();
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void CancelScore()
    {
        _scoreCts?.Cancel();
        StatusMessage = "Cancelling…";
    }

    private void RefreshCanScore()
    {
        CanScore = Images.Count is >= 2 and <= 4;
        ScoreCommand.NotifyCanExecuteChanged();
        if (Images.Count is > 0 and < 2)
        {
            StatusMessage ??= "Add at least 2 images (or a video for frames).";
        }
    }

    private void ResetBlindVote()
    {
        BlindVotePickId = null;
        ScoresRevealed = false;
    }

    private static PlatformPack ResolvePack(string name)
    {
        if (name.Contains("Stories", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Reels", StringComparison.OrdinalIgnoreCase))
        {
            return PlatformPack.MetaStoriesReels;
        }

        if (name.Contains("YouTube", StringComparison.OrdinalIgnoreCase))
        {
            return PlatformPack.YouTubeThumbnail;
        }

        return PlatformPack.MetaFeed;
    }
}
