using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AdCreativeTester.Models;

namespace AdCreativeTester.Services;

public sealed class ScoringService
{
    private static readonly Uri Endpoint = new("https://openrouter.ai/api/v1/chat/completions");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly SettingsService _settingsService;
    private readonly RuleBasedChecks _ruleBasedChecks;
    private readonly HttpClient _http;

    public ScoringService(SettingsService? settingsService = null, RuleBasedChecks? ruleBasedChecks = null, HttpClient? httpClient = null)
    {
        _settingsService = settingsService ?? new SettingsService();
        _ruleBasedChecks = ruleBasedChecks ?? new RuleBasedChecks();
        _http = httpClient ?? CreateClient();
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("HTTP-Referer", "https://local.adcreativetester");
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Title", "Ad Creative Tester");
        return client;
    }

    public async Task<(bool Ok, string Message)> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        var settings = _settingsService.Load();
        var key = _settingsService.GetApiKeyPlaintext(settings);
        if (string.IsNullOrWhiteSpace(key))
        {
            return (false, "No API key saved. Paste your free OpenRouter key and tap Save.");
        }

        try
        {
            using var req = BuildRequest(key, settings.MainModelId, BuildPingBody(settings.MainModelId));
            using var res = await _http.SendAsync(req, cancellationToken);
            if (res.IsSuccessStatusCode)
            {
                return (true, $"Connected. Model {settings.MainModelId} responded.");
            }

            return (false, await FriendlyHttpErrorAsync(res));
        }
        catch (TaskCanceledException)
        {
            return (false, "Connection timed out. Check your internet and try again.");
        }
        catch (HttpRequestException)
        {
            return (false, "No internet or OpenRouter is unreachable.");
        }
    }

    public async Task<ScoreResult> ScoreAsync(
        IReadOnlyList<AdImageItem> images,
        CancellationToken cancellationToken = default,
        ScoreRequestContext? context = null)
    {
        if (images.Count is < 2 or > 4)
        {
            throw new InvalidOperationException("Add between 2 and 4 images (or video frames) to score.");
        }

        context ??= new ScoreRequestContext();
        var settings = _settingsService.Load();
        var key = _settingsService.GetApiKeyPlaintext(settings);
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException("No OpenRouter API key. Add one in Settings (free at openrouter.ai).");
        }

        var ids = new List<string>();
        for (var i = 0; i < images.Count; i++)
        {
            ids.Add(((char)('A' + i)).ToString());
        }

        // Run sequentially — WinRT imaging APIs are not always safe under parallel decode.
        var ruleResults = new RuleBasedCheckResult[images.Count];
        for (var i = 0; i < images.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var check = await _ruleBasedChecks.EvaluateAsync(images[i]);
            check.CreativeId = ids[i];
            ruleResults[i] = check;
        }

        var prompt = BuildChecklistPrompt(ids, context);
        var contentParts = new List<object>
        {
            new { type = "text", text = prompt }
        };

        if (context.BrandLogoJpeg is { Length: > 0 })
        {
            contentParts.Add(new { type = "text", text = "Brand logo reference (judge brand visibility / colour harmony against this):" });
            contentParts.Add(new
            {
                type = "image_url",
                image_url = new { url = "data:image/jpeg;base64," + Convert.ToBase64String(context.BrandLogoJpeg) }
            });
        }

        for (var i = 0; i < images.Count; i++)
        {
            var bytes = images[i].UploadJpegBytes
                ?? throw new InvalidOperationException($"Missing upload bytes for image {ids[i]}.");
            var dataUrl = "data:image/jpeg;base64," + Convert.ToBase64String(bytes);
            contentParts.Add(new { type = "text", text = $"Creative id: {ids[i]}. Label: {images[i].Label}. Aspect: {images[i].AspectLabel}. Size: {images[i].Width}x{images[i].Height}." });
            contentParts.Add(new { type = "image_url", image_url = new { url = dataUrl } });
        }

        string? modelUsed = null;
        string raw;
        try
        {
            (raw, modelUsed) = await CallWithRetryAndFallbackAsync(
                key,
                settings.MainModelId,
                settings.FallbackModelId,
                contentParts,
                cancellationToken);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException(MapException(ex), ex);
        }

        var payload = ParsePayload(raw);
        if (payload is null)
        {
            // One repair pass: ask for JSON only.
            var repairParts = new List<object>
            {
                new { type = "text", text = "Return valid JSON only matching the required schema. No markdown." },
                new { type = "text", text = "Previous reply was invalid. Schema reminder: creatives[], ranking[], winner_reason, confidence, caveat." }
            };
            (raw, modelUsed) = await CallWithRetryAndFallbackAsync(
                key,
                modelUsed ?? settings.MainModelId,
                settings.FallbackModelId,
                repairParts,
                cancellationToken,
                forceJsonOnly: true);

            payload = ParsePayload(raw)
                ?? throw new InvalidOperationException("The model returned invalid JSON twice. Try again or switch models in Settings.");
        }

        var result = MapPayload(payload, modelUsed ?? settings.MainModelId);
        foreach (var check in ruleResults)
        {
            result.RuleChecksByCreativeId[check.CreativeId] = check;
        }

        return result;
    }

    private async Task<(string Content, string ModelUsed)> CallWithRetryAndFallbackAsync(
        string key,
        string mainModel,
        string fallbackModel,
        List<object> contentParts,
        CancellationToken cancellationToken,
        bool forceJsonOnly = false)
    {
        Exception? last = null;
        foreach (var model in new[] { mainModel, fallbackModel }.Where(m => !string.IsNullOrWhiteSpace(m)).Distinct())
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var body = BuildScoreBody(model, contentParts, forceJsonOnly);
                    using var req = BuildRequest(key, model, body);
                    using var res = await _http.SendAsync(req, cancellationToken);
                    if (!res.IsSuccessStatusCode)
                    {
                        var friendly = await FriendlyHttpErrorAsync(res);
                        last = new InvalidOperationException(friendly);
                        // On rate limit / model unavailable, jump to fallback sooner.
                        if ((int)res.StatusCode == 429 || (int)res.StatusCode == 404)
                        {
                            break;
                        }

                        continue;
                    }

                    var json = await res.Content.ReadAsStringAsync(cancellationToken);
                    using var doc = JsonDocument.Parse(json);
                    var content = doc.RootElement
                        .GetProperty("choices")[0]
                        .GetProperty("message")
                        .GetProperty("content")
                        .GetString() ?? string.Empty;
                    return (content, model);
                }
                catch (TaskCanceledException ex)
                {
                    last = ex;
                }
                catch (HttpRequestException ex)
                {
                    last = ex;
                }
                catch (InvalidOperationException ex)
                {
                    last = ex;
                    break;
                }
            }
        }

        throw last ?? new InvalidOperationException("Scoring failed for an unknown reason.");
    }

    private static HttpRequestMessage BuildRequest(string key, string model, object body)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        // model captured in body; keep parameter for clarity/logging without leaking key
        _ = model;
        return req;
    }

    private static object BuildPingBody(string model) => new
    {
        model,
        temperature = 0.2,
        // Reasoning models (e.g. muse-ember) share the output budget with visible text.
        max_tokens = 256,
        messages = new object[]
        {
            new { role = "user", content = "Reply with the single word OK" }
        }
    };

    private static object BuildScoreBody(string model, List<object> contentParts, bool forceJsonOnly)
    {
        var messages = new List<object>
        {
            new
            {
                role = "user",
                content = contentParts
            }
        };

        if (forceJsonOnly)
        {
            messages.Insert(0, new { role = "system", content = "Return valid JSON only. No markdown fences." });
        }

        // Reserve a large completion budget so reasoning-enabled free models still return visible JSON.
        return new Dictionary<string, object?>
        {
            ["model"] = model,
            ["temperature"] = 0.2,
            ["max_tokens"] = 2500,
            ["messages"] = messages,
            ["reasoning"] = new Dictionary<string, object?> { ["effort"] = "low" }
        };
    }

    private static string BuildChecklistPrompt(IReadOnlyList<string> ids, ScoreRequestContext context)
    {
        var idList = string.Join(", ", ids);
        var sb = new StringBuilder();
        sb.AppendLine("You are a performance-marketing creative reviewer. Score each ad image 0 to 10 on these criteria, each with a one-line reason:");
        sb.AppendLine("1. Hook / stopping power in a fast mobile feed");
        sb.AppendLine("2. One clear focal point");
        sb.AppendLine("3. Product visibility");
        sb.AppendLine("4. Text amount and legibility on a phone screen");
        sb.AppendLine("5. Offer or value clarity");
        sb.AppendLine("6. Call to action clarity");
        sb.AppendLine("7. Brand visibility");
        sb.AppendLine("8. Contrast and colour pop");
        sb.AppendLine("9. Emotion or human presence");
        sb.AppendLine("10. Platform fit for the stated aspect ratio");
        sb.AppendLine();
        sb.AppendLine(PlatformPackCatalog.ChecklistAddendum(context.Platform));
        if (!string.IsNullOrWhiteSpace(context.PromptNotes))
        {
            sb.AppendLine($"Campaign / offer notes from the marketer (use for offer & CTA judgment): {context.PromptNotes}");
        }

        if (context.BrandKit is not null)
        {
            var brand = new BrandKitService().DescribeForPrompt(context.BrandKit);
            sb.AppendLine(brand);
        }

        if (context.Competitor is not null)
        {
            sb.AppendLine("Compare creatives against this competitor landing-page context (text/meta only, not a live visual render):");
            sb.AppendLine(context.Competitor.SummaryForPrompt);
        }

        if (!string.IsNullOrWhiteSpace(context.BlindVoteWinnerId))
        {
            sb.AppendLine($"A human already picked {context.BlindVoteWinnerId} blind — still score independently; do not bias ranking toward that pick.");
        }

        sb.AppendLine($"Creatives to score (use these ids exactly): {idList}");
        sb.AppendLine();
        sb.AppendLine("Return ONLY JSON in this shape:");
        sb.AppendLine("{ \"creatives\": [ { \"id\": \"A\", \"overall\": 0-100, \"criteria\": [ { \"name\": \"...\", \"score\": 0-10, \"reason\": \"...\" } ], \"strengths\": [\"...\"], \"fixes\": [\"...\"] } ], \"ranking\": [\"B\", \"A\"], \"winner_reason\": \"...\", \"confidence\": \"low | medium | high\", \"caveat\": \"...\" }");
        sb.AppendLine("These are AI estimates of creative best practice, not measured ad performance.");
        return sb.ToString();
    }

    private static OpenRouterScorePayload? ParsePayload(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var text = raw.Trim();
        var fence = Regex.Match(text, "```(?:json)?\\s*([\\s\\S]*?)```", RegexOptions.IgnoreCase);
        if (fence.Success)
        {
            text = fence.Groups[1].Value.Trim();
        }

        try
        {
            var payload = JsonSerializer.Deserialize<OpenRouterScorePayload>(text, JsonOptions);
            if (payload?.Creatives is null || payload.Creatives.Count == 0 || payload.Ranking is null)
            {
                return null;
            }

            return payload;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ScoreResult MapPayload(OpenRouterScorePayload payload, string modelUsed)
    {
        return new ScoreResult
        {
            ModelUsed = modelUsed,
            WinnerReason = payload.WinnerReason ?? string.Empty,
            Confidence = payload.Confidence ?? "medium",
            Caveat = payload.Caveat ?? string.Empty,
            Ranking = payload.Ranking ?? [],
            Creatives = (payload.Creatives ?? []).Select(c => new CreativeScore
            {
                Id = c.Id ?? string.Empty,
                Overall = c.Overall,
                Strengths = c.Strengths ?? [],
                Fixes = c.Fixes ?? [],
                Criteria = (c.Criteria ?? []).Select(x => new CriterionScore
                {
                    Name = x.Name ?? string.Empty,
                    Score = x.Score,
                    Reason = x.Reason ?? string.Empty
                }).ToList()
            }).ToList()
        };
    }

    private static async Task<string> FriendlyHttpErrorAsync(HttpResponseMessage res)
    {
        var code = (int)res.StatusCode;
        var body = await res.Content.ReadAsStringAsync();
        return code switch
        {
            401 or 403 => "Invalid OpenRouter API key. Check Settings.",
            429 => "Rate limit hit (free models have daily limits). Try later or switch models.",
            404 => "Model unavailable. Edit the model id in Settings or use the fallback.",
            _ => $"OpenRouter error ({code}). {(string.IsNullOrWhiteSpace(body) ? res.ReasonPhrase : TrimBody(body))}"
        };
    }

    private static string MapException(Exception ex) => ex switch
    {
        TaskCanceledException => "Scoring timed out after 60 seconds. Try again.",
        HttpRequestException => "No internet or OpenRouter is unreachable.",
        _ => ex.Message
    };

    private static string TrimBody(string body) =>
        body.Length <= 180 ? body : body[..180] + "…";
}
