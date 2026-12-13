namespace AdCreativeTester.Models;

public sealed class HistoryIndex
{
    public List<HistoryListItem> Items { get; set; } = [];
}

public sealed class HistoryListItem
{
    public string Id { get; set; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; set; }

    public string WinnerId { get; set; } = string.Empty;

    public string ModelUsed { get; set; } = string.Empty;

    public List<string> Labels { get; set; } = [];

    public string? SearchBlob { get; set; }

    /// <summary>User-entered: did AI pick match real winner?</summary>
    public bool? AiMatchedRealWinner { get; set; }
}

public sealed class HistoryRecord
{
    public string Id { get; set; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; set; }

    public ScoreResult Score { get; set; } = new();

    public List<HistoryCreative> Creatives { get; set; } = [];

    public Dictionary<string, double?> RealCtrPercent { get; set; } = new();

    public Dictionary<string, double?> RealCostPerResult { get; set; } = new();

    public bool? AiMatchedRealWinner { get; set; }
}

public sealed class HistoryCreative
{
    public string Id { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string ThumbnailFileName { get; set; } = string.Empty;

    public int Width { get; set; }

    public int Height { get; set; }

    public string AspectLabel { get; set; } = "other";
}
