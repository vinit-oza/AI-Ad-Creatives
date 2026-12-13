using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using AdCreativeTester.Models;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace AdCreativeTester.Services;

public sealed class HistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string HistoryRoot { get; } =
        Path.Combine(SettingsService.AppDataDirectory, "history");

    public static string IndexPath { get; } = Path.Combine(HistoryRoot, "history.json");

    public async Task<HistoryRecord> SaveTestAsync(
        ScoreResult score,
        IReadOnlyList<AdImageItem> images,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(HistoryRoot);
        var id = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss") + "-" + Guid.NewGuid().ToString("N")[..8];
        var folder = Path.Combine(HistoryRoot, id);
        Directory.CreateDirectory(folder);

        var creatives = new List<HistoryCreative>();
        for (var i = 0; i < images.Count; i++)
        {
            var letter = ((char)('A' + i)).ToString();
            var fileName = $"thumb_{letter}.jpg";
            var thumbPath = Path.Combine(folder, fileName);

            // Prefer existing upload JPEG resized already at 1024; for history store a compact thumb.
            var bytes = images[i].UploadJpegBytes;
            if (bytes is { Length: > 0 })
            {
                await File.WriteAllBytesAsync(thumbPath, await MakeThumbAsync(bytes), cancellationToken);
            }

            creatives.Add(new HistoryCreative
            {
                Id = letter,
                Label = string.IsNullOrWhiteSpace(images[i].Label) ? $"Version {letter}" : images[i].Label,
                ThumbnailFileName = fileName,
                Width = images[i].Width,
                Height = images[i].Height,
                AspectLabel = images[i].AspectLabel
            });
        }

        var record = new HistoryRecord
        {
            Id = id,
            CreatedUtc = DateTimeOffset.UtcNow,
            Score = score,
            Creatives = creatives
        };

        var recordPath = Path.Combine(folder, "result.json");
        await File.WriteAllTextAsync(recordPath, JsonSerializer.Serialize(record, JsonOptions), cancellationToken);

        var index = await LoadIndexAsync(cancellationToken);
        index.Items.Insert(0, new HistoryListItem
        {
            Id = id,
            CreatedUtc = record.CreatedUtc,
            WinnerId = score.Ranking.FirstOrDefault() ?? string.Empty,
            ModelUsed = score.ModelUsed,
            Labels = creatives.Select(c => c.Label).ToList(),
            SearchBlob = string.Join(' ', creatives.Select(c => c.Label)) + " " + score.ModelUsed + " " + score.WinnerReason,
            AiMatchedRealWinner = null
        });
        await SaveIndexAsync(index, cancellationToken);

        return record;
    }

    public async Task<HistoryIndex> LoadIndexAsync(CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(HistoryRoot);
        if (!File.Exists(IndexPath))
        {
            return new HistoryIndex();
        }

        var json = await File.ReadAllTextAsync(IndexPath, cancellationToken);
        return JsonSerializer.Deserialize<HistoryIndex>(json, JsonOptions) ?? new HistoryIndex();
    }

    public async Task SaveIndexAsync(HistoryIndex index, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(HistoryRoot);
        await File.WriteAllTextAsync(IndexPath, JsonSerializer.Serialize(index, JsonOptions), cancellationToken);
    }

    public async Task<HistoryRecord?> LoadRecordAsync(string id, CancellationToken cancellationToken = default)
    {
        var path = Path.Combine(HistoryRoot, id, "result.json");
        if (!File.Exists(path))
        {
            return null;
        }

        var json = await File.ReadAllTextAsync(path, cancellationToken);
        return JsonSerializer.Deserialize<HistoryRecord>(json, JsonOptions);
    }

    public async Task SaveRecordAsync(HistoryRecord record, CancellationToken cancellationToken = default)
    {
        var folder = Path.Combine(HistoryRoot, record.Id);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "result.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(record, JsonOptions), cancellationToken);

        var index = await LoadIndexAsync(cancellationToken);
        var item = index.Items.FirstOrDefault(i => i.Id == record.Id);
        if (item is not null)
        {
            item.AiMatchedRealWinner = record.AiMatchedRealWinner;
            await SaveIndexAsync(index, cancellationToken);
        }
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var folder = Path.Combine(HistoryRoot, id);
        if (Directory.Exists(folder))
        {
            await Task.Run(() => Directory.Delete(folder, recursive: true), cancellationToken);
        }

        var index = await LoadIndexAsync(cancellationToken);
        index.Items.RemoveAll(i => i.Id == id);
        await SaveIndexAsync(index, cancellationToken);
    }

    public string GetThumbnailPath(string historyId, string fileName) =>
        Path.Combine(HistoryRoot, historyId, fileName);

    public async Task<BitmapImage?> LoadThumbnailAsync(string historyId, string fileName)
    {
        var path = GetThumbnailPath(historyId, fileName);
        if (!File.Exists(path))
        {
            return null;
        }

        var bytes = await File.ReadAllBytesAsync(path);
        var mem = new InMemoryRandomAccessStream();
        try
        {
            // Avoid AsStreamForWrite — disposing the wrapper also disposes this stream.
            await mem.WriteAsync(bytes.AsBuffer());
            mem.Seek(0);
            var image = new BitmapImage();
            await image.SetSourceAsync(mem);
            return image;
        }
        finally
        {
            mem.Dispose();
        }
    }

    public async Task<(int Matched, int Logged, double Rate)> GetAgreementRateAsync(CancellationToken cancellationToken = default)
    {
        var index = await LoadIndexAsync(cancellationToken);
        var logged = index.Items.Where(i => i.AiMatchedRealWinner.HasValue).ToList();
        var matched = logged.Count(i => i.AiMatchedRealWinner == true);
        var rate = logged.Count == 0 ? 0 : matched / (double)logged.Count;
        return (matched, logged.Count, rate);
    }

    public async Task<List<AgreementWeekPoint>> GetAgreementTrendAsync(int weeks = 8, CancellationToken cancellationToken = default)
    {
        var index = await LoadIndexAsync(cancellationToken);
        var today = DateTime.UtcNow.Date;
        var start = today.AddDays(-(int)today.DayOfWeek); // week starting Sunday UTC
        var points = new List<AgreementWeekPoint>();
        for (var w = weeks - 1; w >= 0; w--)
        {
            var weekStart = start.AddDays(-7 * w);
            var weekEnd = weekStart.AddDays(7);
            var inWeek = index.Items
                .Where(i => i.AiMatchedRealWinner.HasValue &&
                            i.CreatedUtc.UtcDateTime >= weekStart &&
                            i.CreatedUtc.UtcDateTime < weekEnd)
                .ToList();
            points.Add(new AgreementWeekPoint
            {
                WeekStart = weekStart,
                Logged = inWeek.Count,
                Matched = inWeek.Count(i => i.AiMatchedRealWinner == true)
            });
        }

        return points;
    }

    public async Task<byte[]?> LoadThumbnailBytesAsync(string historyId, string fileName)
    {
        var path = GetThumbnailPath(historyId, fileName);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path) : null;
    }

    private static async Task<byte[]> MakeThumbAsync(byte[] jpegBytes)
    {
        // History already receives ~1024 JPEG; keep as-is if small enough, else rewrite via file copy.
        if (jpegBytes.Length <= 180_000)
        {
            return jpegBytes;
        }

        // For large payloads just store truncated isn't valid JPEG — write full bytes; ImageService already capped size.
        return await Task.FromResult(jpegBytes);
    }
}
