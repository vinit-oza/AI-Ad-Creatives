using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media.Imaging;

namespace AdCreativeTester.Models;

public partial class AdImageItem : ObservableObject
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public string FilePath { get; init; } = string.Empty;

    public string FileName { get; init; } = string.Empty;

    public long FileSizeBytes { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public string AspectLabel { get; init; } = "other";

    public string FormatExtension { get; init; } = string.Empty;

    /// <summary>1024px longest-side JPEG bytes for scoring upload / PDF embed.</summary>
    public byte[]? UploadJpegBytes { get; set; }

    [ObservableProperty]
    private string _label = string.Empty;

    [ObservableProperty]
    private BitmapImage? _thumbnail;

    public string FileSizeDisplay =>
        FileSizeBytes >= 1_048_576
            ? $"{FileSizeBytes / 1_048_576d:0.0} MB"
            : $"{Math.Max(1, FileSizeBytes / 1024)} KB";
}
