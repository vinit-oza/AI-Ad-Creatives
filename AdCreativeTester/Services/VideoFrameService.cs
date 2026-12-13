using System.Runtime.InteropServices.WindowsRuntime;
using AdCreativeTester.Models;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.Storage.Streams;

namespace AdCreativeTester.Services;

/// <summary>
/// Extracts JPEG key frames from the first ~3 seconds of a video for scoring.
/// </summary>
public sealed class VideoFrameService
{
    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".m4v", ".wmv"
    };

    public async Task<List<AdImageItem>> ExtractFirstThreeSecondsAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var file = await StorageFile.GetFileFromPathAsync(filePath);
        var clip = await MediaClip.CreateFromFileAsync(file);
        var composition = new MediaComposition();
        composition.Clips.Add(clip);

        var times = new[] { 0.0, 1.0, 2.5 };
        var items = new List<AdImageItem>();
        var letterBase = Path.GetFileNameWithoutExtension(file.Name);

        for (var i = 0; i < times.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var t = TimeSpan.FromSeconds(Math.Min(times[i], Math.Max(0.1, clip.OriginalDuration.TotalSeconds - 0.05)));
            using var thumbStream = await composition.GetThumbnailAsync(
                t, 1024, 1024, VideoFramePrecision.NearestFrame);

            var jpeg = await EncodeStreamToJpegAsync(thumbStream);
            var bitmap = await CreateBitmapImageAsync(jpeg);

            items.Add(new AdImageItem
            {
                FilePath = filePath,
                FileName = $"{letterBase}_t{times[i]:0.#}s.jpg",
                FileSizeBytes = jpeg.LongLength,
                Width = 1024,
                Height = 1024,
                AspectLabel = ImageService.GetAspectLabel(1024, 1024),
                FormatExtension = "JPEG",
                UploadJpegBytes = jpeg,
                Thumbnail = bitmap,
                Label = $"Video {i + 1} ({times[i]:0.#}s)"
            });
        }

        return items;
    }

    private static async Task<byte[]> EncodeStreamToJpegAsync(IRandomAccessStream thumbStream)
    {
        thumbStream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(thumbStream);
        using var soft = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        using var convertible = SoftwareBitmap.Convert(soft, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
        var mem = new InMemoryRandomAccessStream();
        try
        {
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, mem);
            encoder.SetSoftwareBitmap(convertible);
            await encoder.FlushAsync();
            mem.Seek(0);
            var size = (uint)mem.Size;
            var buffer = new Windows.Storage.Streams.Buffer(size);
            await mem.ReadAsync(buffer, size, InputStreamOptions.None);
            return buffer.ToArray();
        }
        finally
        {
            mem.Dispose();
        }
    }

    private static async Task<BitmapImage> CreateBitmapImageAsync(byte[] jpegBytes)
    {
        var mem = new InMemoryRandomAccessStream();
        try
        {
            await mem.WriteAsync(jpegBytes.AsBuffer());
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
}
