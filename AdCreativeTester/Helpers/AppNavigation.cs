using AdCreativeTester.Models;
using AdCreativeTester.Views;
using Microsoft.UI.Xaml.Controls;

namespace AdCreativeTester.Helpers;

public static class AppNavigation
{
    public static Frame? ContentFrame { get; set; }

    public static NavigationView? NavView { get; set; }

    public static void GoToTest()
    {
        SelectNav("Test");
        ContentFrame?.Navigate(typeof(TestPage), null, AnimationHelper.CreatePageTransition());
    }

    public static void GoToHistory()
    {
        SelectNav("History");
        ContentFrame?.Navigate(typeof(HistoryPage), null, AnimationHelper.CreatePageTransition());
    }

    public static void GoToSettings()
    {
        SelectNav("Settings");
        ContentFrame?.Navigate(typeof(SettingsPage), null, AnimationHelper.CreatePageTransition());
    }

    public static void GoToResults(ResultsNavigationArgs args)
    {
        // Results is not a nav item — leave selection as-is.
        ContentFrame?.Navigate(typeof(ResultsPage), args, AnimationHelper.CreatePageTransition());
    }

    private static void SelectNav(string tag)
    {
        if (NavView?.MenuItems is null)
        {
            return;
        }

        foreach (var item in NavView.MenuItems.OfType<NavigationViewItem>())
        {
            if (item.Tag is string t && t == tag)
            {
                NavView.SelectedItem = item;
                break;
            }
        }
    }
}

public sealed class ResultsNavigationArgs
{
    public required ScoreResult Score { get; init; }

    public required IReadOnlyList<CreativeDisplayItem> Creatives { get; init; }

    public string? HistoryId { get; init; }

    public string? PromptNotes { get; init; }

    public string? PlatformName { get; init; }

    public string? BlindVoteLine { get; init; }
}

public sealed class CreativeDisplayItem
{
    public string Id { get; init; } = string.Empty;

    public string Label { get; init; } = string.Empty;

    public string? ThumbnailPath { get; init; }

    public Microsoft.UI.Xaml.Media.Imaging.BitmapImage? Thumbnail { get; set; }

    /// <summary>JPEG bytes used for OpenRouter upload / image-edit reference / PDF embed.</summary>
    public byte[]? UploadJpegBytes { get; set; }

    public CreativeScore? Score { get; set; }

    public RuleBasedCheckResult? RuleCheck { get; set; }

    public bool IsWinner { get; set; }

    public int Rank { get; set; }
}
