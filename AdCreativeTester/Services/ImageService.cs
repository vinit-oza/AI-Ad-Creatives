using System.Runtime.InteropServices.WindowsRuntime;
using AdCreativeTester.Models;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace AdCreativeTester.Services;

public sealed class ImageService
{
    public const long MaxFileBytes = 10L * 1024 * 1024;

    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp"
    };

    public async Task<AdImageItem> LoadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        // Decode/encode off the UI thread; BitmapImage must be created on the UI thread.
        var prepared = await Task.Run(async () => await PrepareAsync(filePath, cancellationToken), cancellationToken);
        prepared.Thumbnail = await CreateBitmapImageAsync(prepared.ThumbJpegBytes);
        prepared.ThumbJpegBytes = Array.Empty<byte>();
        return prepared.ToItem();
    }

    private static async Task<PreparedImage> PrepareAsync(string filePath, CancellationToken cancellationToken)
    {
        var file = await StorageFile.GetFileFromPathAsync(filePath);
        var props = await file.GetBasicPropertiesAsync();
        cancellationToken.ThrowIfCancellationRequested();

        if ((long)props.Size > MaxFileBytes)
        {
            throw new InvalidOperationException($"\"{file.Name}\" is larger than 10 MB.");
        }

        var ext = Path.GetExtension(file.Path);
        if (!AllowedExtensions.Contains(ext))
        {
            throw new InvalidOperationException($"\"{file.Name}\" is not a supported type. Use PNG, JPG, JPEG, or WEBP.");
        }

        // Copy file bytes first so we never keep a StorageFile stream around across encodes.
        byte[] fileBytes;
        using (var fileStream = await file.OpenReadAsync())
        {
            fileBytes = await ReadAllBytesAsync(fileStream);
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var input = new InMemoryRandomAccessStream();
        await input.WriteAsync(fileBytes.AsBuffer());
        input.Seek(0);

        var decoder = await BitmapDecoder.CreateAsync(input);
        cancellationToken.ThrowIfCancellationRequested();

        var width = (int)decoder.PixelWidth;
        var height = (int)decoder.PixelHeight;

        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied);
        cancellationToken.ThrowIfCancellationRequested();

        // Clone per encode so BitmapEncoder cannot invalidate a shared bitmap between thumb and upload.
        var thumbBytes = await EncodeScaledJpegAsync(softwareBitmap, 256, 0.85);
        var uploadBytes = await EncodeScaledJpegAsync(softwareBitmap, 1024, 0.85);

        return new PreparedImage
        {
            FilePath = file.Path,
            FileName = file.Name,
            FileSizeBytes = (long)props.Size,
            Width = width,
            Height = height,
            AspectLabel = GetAspectLabel(width, height),
            FormatExtension = ext.TrimStart('.').ToUpperInvariant(),
            UploadJpegBytes = uploadBytes,
            ThumbJpegBytes = thumbBytes
        };
    }

    public static string GetAspectLabel(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return "other";
        }

        var ratio = width / (double)height;
        if (Nearly(ratio, 1.0)) return "1:1";
        if (Nearly(ratio, 4.0 / 5.0)) return "4:5";
        if (Nearly(ratio, 9.0 / 16.0)) return "9:16";
        if (Nearly(ratio, 16.0 / 9.0)) return "16:9";
        return "other";
    }

    private static bool Nearly(double value, double target, double tolerance = 0.04)
        => Math.Abs(value - target) <= tolerance;

    private static async Task<byte[]> EncodeScaledJpegAsync(SoftwareBitmap source, int maxSide, double quality)
    {
        var longest = Math.Max(source.PixelWidth, source.PixelHeight);
        var scale = Math.Min(1d, maxSide / (double)longest);
        var targetWidth = Math.Max(1u, (uint)Math.Round(source.PixelWidth * scale));
        var targetHeight = Math.Max(1u, (uint)Math.Round(source.PixelHeight * scale));

        // Independent copy for this encode — avoids disposed/shared SoftwareBitmap across calls.
        using var frame = SoftwareBitmap.Copy(source);
        using var convertible = SoftwareBitmap.Convert(frame, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);

        var mem = new InMemoryRandomAccessStream();
        try
        {
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, mem);
            encoder.SetSoftwareBitmap(convertible);
            encoder.BitmapTransform.ScaledWidth = targetWidth;
            encoder.BitmapTransform.ScaledHeight = targetHeight;
            encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
            encoder.IsThumbnailGenerated = false;

            var props = new BitmapPropertySet
            {
                ["ImageQuality"] = new BitmapTypedValue(quality, Windows.Foundation.PropertyType.Single)
            };
            await encoder.BitmapProperties.SetPropertiesAsync(props);
            await encoder.FlushAsync();

            mem.Seek(0);
            return await ReadAllBytesAsync(mem);
        }
        finally
        {
            mem.Dispose();
        }
    }

    private static async Task<BitmapImage> CreateBitmapImageAsync(byte[] jpegBytes)
    {
        // Do NOT use AsStreamForWrite(): disposing that .NET wrapper also disposes the
        // IRandomAccessStream, which breaks SetSourceAsync / later Image binding.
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
            // SetSourceAsync has finished copying pixels; safe to close.
            mem.Dispose();
        }
    }

    private static async Task<byte[]> ReadAllBytesAsync(IRandomAccessStream stream)
    {
        var size = (uint)stream.Size;
        var buffer = new Windows.Storage.Streams.Buffer(size);
        await stream.ReadAsync(buffer, size, InputStreamOptions.None);
        return buffer.ToArray();
    }

    private sealed class PreparedImage
    {
        public string FilePath { get; init; } = string.Empty;
        public string FileName { get; init; } = string.Empty;
        public long FileSizeBytes { get; init; }
        public int Width { get; init; }
        public int Height { get; init; }
        public string AspectLabel { get; init; } = string.Empty;
        public string FormatExtension { get; init; } = string.Empty;
        public byte[] UploadJpegBytes { get; init; } = Array.Empty<byte>();
        public byte[] ThumbJpegBytes { get; set; } = Array.Empty<byte>();
        public BitmapImage? Thumbnail { get; set; }

        public AdImageItem ToItem() => new()
        {
            FilePath = FilePath,
            FileName = FileName,
            FileSizeBytes = FileSizeBytes,
            Width = Width,
            Height = Height,
            AspectLabel = AspectLabel,
            FormatExtension = FormatExtension,
            UploadJpegBytes = UploadJpegBytes,
            Thumbnail = Thumbnail,
            Label = string.Empty
        };
    }
}
