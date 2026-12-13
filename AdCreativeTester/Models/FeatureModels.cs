namespace AdCreativeTester.Models;

public enum PlatformPack
{
    MetaFeed = 0,
    MetaStoriesReels = 1,
    YouTubeThumbnail = 2
}

public static class PlatformPackCatalog
{
    public static string DisplayName(PlatformPack pack) => pack switch
    {
        PlatformPack.MetaStoriesReels => "Meta Stories / Reels (9:16)",
        PlatformPack.YouTubeThumbnail => "YouTube thumbnail (16:9)",
        _ => "Meta feed (1:1 / 4:5)"
    };

    public static string ChecklistAddendum(PlatformPack pack) => pack switch
    {
        PlatformPack.MetaStoriesReels =>
            "Platform pack: Meta Stories/Reels. Prefer 9:16, large safe margins for UI chrome, vertical storytelling, sound-off readable text.",
        PlatformPack.YouTubeThumbnail =>
            "Platform pack: YouTube thumbnail. Prefer 16:9, face + high contrast title text, curiosity gap, avoid tiny logos.",
        _ =>
            "Platform pack: Meta feed. Prefer 1:1 or 4:5, strong first-frame hook, mobile feed readability."
    };
}

public sealed class BrandKit
{
    public string? LogoFileName { get; set; }

    public string PrimaryHex { get; set; } = "#0F766E";

    public string SecondaryHex { get; set; } = "#134E4A";

    public string AccentHex { get; set; } = "#F59E0B";

    public string Notes { get; set; } = string.Empty;
}

public sealed class CompetitorSnapshot
{
    public string Url { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string? OgImageUrl { get; set; }

    public string SummaryForPrompt =>
        $"Competitor landing page {Url}. Title: {Title}. Description: {Description}." +
        (string.IsNullOrWhiteSpace(OgImageUrl) ? "" : $" OG image: {OgImageUrl}.");
}

public sealed class ScoreRequestContext
{
    public string? PromptNotes { get; set; }

    public PlatformPack Platform { get; set; } = PlatformPack.MetaFeed;

    public BrandKit? BrandKit { get; set; }

    public byte[]? BrandLogoJpeg { get; set; }

    public CompetitorSnapshot? Competitor { get; set; }

    /// <summary>Blind vote pick (A/B/C/D) before AI reveal.</summary>
    public string? BlindVoteWinnerId { get; set; }
}

public sealed class AgreementWeekPoint
{
    public DateTime WeekStart { get; set; }

    public int Logged { get; set; }

    public int Matched { get; set; }

    public double Rate => Logged == 0 ? 0 : Matched / (double)Logged;

    public string Label => WeekStart.ToString("dd MMM");
}
