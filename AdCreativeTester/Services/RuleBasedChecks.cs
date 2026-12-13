using System.Runtime.InteropServices.WindowsRuntime;
using AdCreativeTester.Models;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace AdCreativeTester.Services;

public sealed class RuleBasedChecks
{
    public async Task<RuleBasedCheckResult> EvaluateAsync(AdImageItem image)
    {
        var aspect = image.AspectLabel is "1:1" or "4:5"
            ? $"Meta feed fit: {image.AspectLabel} looks good for feed."
            : image.AspectLabel is "9:16"
                ? "Stories/Reels fit: 9:16 looks good for vertical."
                : $"Aspect {image.AspectLabel}: not ideal for Meta feed (prefer 1:1 or 4:5) or Stories/Reels (9:16).";

        var shortSide = Math.Min(image.Width, image.Height);
        var resolution = shortSide >= 1080
            ? $"Resolution OK: short side {shortSide}px."
            : $"Low resolution: short side {shortSide}px (warn under 1080px).";

        var brightness = await EstimateBrightnessContrastAsync(image.UploadJpegBytes);

        return new RuleBasedCheckResult
        {
            CreativeId = string.IsNullOrWhiteSpace(image.Label) ? image.Id : image.Label,
            AspectFit = aspect,
            Resolution = resolution,
            BrightnessContrast = brightness
        };
    }

    private static async Task<string> EstimateBrightnessContrastAsync(byte[]? jpegBytes)
    {
        if (jpegBytes is null || jpegBytes.Length == 0)
        {
            return "Brightness/contrast: unavailable (no upload bytes).";
        }

        try
        {
            // Avoid AsStreamForWrite — disposing the .NET wrapper disposes this stream too.
            using var mem = new InMemoryRandomAccessStream();
            await mem.WriteAsync(jpegBytes.AsBuffer());
            mem.Seek(0);

            var decoder = await BitmapDecoder.CreateAsync(mem);
            var pixels = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Ignore,
                new BitmapTransform
                {
                    ScaledWidth = 64,
                    ScaledHeight = 64,
                    InterpolationMode = BitmapInterpolationMode.Linear
                },
                ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage);

            var bytes = pixels.DetachPixelData();
            double sum = 0;
            double sumSq = 0;
            var count = bytes.Length / 4;
            for (var i = 0; i < bytes.Length; i += 4)
            {
                var luma = (0.2126 * bytes[i + 2] + 0.7152 * bytes[i + 1] + 0.0722 * bytes[i]) / 255.0;
                sum += luma;
                sumSq += luma * luma;
            }

            var mean = sum / count;
            var variance = (sumSq / count) - (mean * mean);
            var contrast = Math.Sqrt(Math.Max(0, variance));

            var brightLabel = mean < 0.25 ? "dark" : mean > 0.75 ? "bright" : "balanced";
            var contrastLabel = contrast < 0.12 ? "low contrast" : contrast > 0.28 ? "high contrast" : "moderate contrast";
            return $"Average look: {brightLabel}, {contrastLabel} (rule-based estimate).";
        }
        catch (Exception)
        {
            return "Brightness/contrast: could not analyse image.";
        }
    }
}
