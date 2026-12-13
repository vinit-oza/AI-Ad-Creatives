using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using AdCreativeTester.Models;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace AdCreativeTester.Services;

public sealed class BrandKitService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string BrandDir { get; } =
        Path.Combine(SettingsService.AppDataDirectory, "brand");

    public static string BrandJsonPath { get; } = Path.Combine(BrandDir, "brandkit.json");

    public BrandKit Load()
    {
        Directory.CreateDirectory(BrandDir);
        if (!File.Exists(BrandJsonPath))
        {
            return new BrandKit();
        }

        return JsonSerializer.Deserialize<BrandKit>(File.ReadAllText(BrandJsonPath), JsonOptions) ?? new BrandKit();
    }

    public void Save(BrandKit kit)
    {
        Directory.CreateDirectory(BrandDir);
        File.WriteAllText(BrandJsonPath, JsonSerializer.Serialize(kit, JsonOptions));
    }

    public async Task SetLogoFromFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(BrandDir);
        var file = await StorageFile.GetFileFromPathAsync(filePath);
        using var stream = await file.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        using var soft = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        using var convertible = SoftwareBitmap.Convert(soft, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);

        var mem = new InMemoryRandomAccessStream();
        try
        {
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, mem);
            encoder.SetSoftwareBitmap(convertible);
            var scale = Math.Min(1d, 512d / Math.Max(soft.PixelWidth, soft.PixelHeight));
            encoder.BitmapTransform.ScaledWidth = Math.Max(1u, (uint)Math.Round(soft.PixelWidth * scale));
            encoder.BitmapTransform.ScaledHeight = Math.Max(1u, (uint)Math.Round(soft.PixelHeight * scale));
            await encoder.FlushAsync();
            mem.Seek(0);
            var size = (uint)mem.Size;
            var buffer = new Windows.Storage.Streams.Buffer(size);
            await mem.ReadAsync(buffer, size, InputStreamOptions.None);
            var bytes = buffer.ToArray();
            var name = "logo.jpg";
            await File.WriteAllBytesAsync(Path.Combine(BrandDir, name), bytes, cancellationToken);
            var kit = Load();
            kit.LogoFileName = name;
            Save(kit);
        }
        finally
        {
            mem.Dispose();
        }
    }

    public async Task<byte[]?> LoadLogoJpegAsync()
    {
        var kit = Load();
        if (string.IsNullOrWhiteSpace(kit.LogoFileName))
        {
            return null;
        }

        var path = Path.Combine(BrandDir, kit.LogoFileName);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path) : null;
    }

    public string DescribeForPrompt(BrandKit kit) =>
        $"Brand kit colours — primary {kit.PrimaryHex}, secondary {kit.SecondaryHex}, accent {kit.AccentHex}. " +
        (string.IsNullOrWhiteSpace(kit.Notes) ? "" : $"Brand notes: {kit.Notes}. ") +
        (string.IsNullOrWhiteSpace(kit.LogoFileName) ? "No logo uploaded." : "A brand logo image is attached — judge brand visibility against it.");
}
