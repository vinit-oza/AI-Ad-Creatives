using System.Text.Json.Serialization;

namespace AdCreativeTester.Models;

public sealed class ScoreResult
{
    public List<CreativeScore> Creatives { get; set; } = [];

    public List<string> Ranking { get; set; } = [];

    public string WinnerReason { get; set; } = string.Empty;

    public string Confidence { get; set; } = "medium";

    public string Caveat { get; set; } = string.Empty;

    public string ModelUsed { get; set; } = string.Empty;

    public Dictionary<string, RuleBasedCheckResult> RuleChecksByCreativeId { get; set; } = new();
}

public sealed class CreativeScore
{
    public string Id { get; set; } = string.Empty;

    public int Overall { get; set; }

    public List<CriterionScore> Criteria { get; set; } = [];

    public List<string> Strengths { get; set; } = [];

    public List<string> Fixes { get; set; } = [];
}

public sealed class CriterionScore
{
    public string Name { get; set; } = string.Empty;

    public double Score { get; set; }

    public string Reason { get; set; } = string.Empty;
}

public sealed class RuleBasedCheckResult
{
    public string CreativeId { get; set; } = string.Empty;

    public string AspectFit { get; set; } = string.Empty;

    public string Resolution { get; set; } = string.Empty;

    public string BrightnessContrast { get; set; } = string.Empty;
}

/// <summary>Wire shape returned by the model (validated in ScoringService).</summary>
public sealed class OpenRouterScorePayload
{
    [JsonPropertyName("creatives")]
    public List<OpenRouterCreative>? Creatives { get; set; }

    [JsonPropertyName("ranking")]
    public List<string>? Ranking { get; set; }

    [JsonPropertyName("winner_reason")]
    public string? WinnerReason { get; set; }

    [JsonPropertyName("confidence")]
    public string? Confidence { get; set; }

    [JsonPropertyName("caveat")]
    public string? Caveat { get; set; }
}

public sealed class OpenRouterCreative
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("overall")]
    public int Overall { get; set; }

    [JsonPropertyName("criteria")]
    public List<OpenRouterCriterion>? Criteria { get; set; }

    [JsonPropertyName("strengths")]
    public List<string>? Strengths { get; set; }

    [JsonPropertyName("fixes")]
    public List<string>? Fixes { get; set; }
}

public sealed class OpenRouterCriterion
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("score")]
    public double Score { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }
}
