using AdCreativeTester.Helpers;
using AdCreativeTester.Models;
using AdCreativeTester.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace AdCreativeTester.Views;

public sealed partial class TestPage : Page
{
    public TestViewModel ViewModel { get; } = new();

    public TestPage()
    {
        InitializeComponent();
        Loaded += TestPage_Loaded;
    }

    private void TestPage_Loaded(object sender, RoutedEventArgs e)
    {
        AnimationHelper.AttachPressAnimation(DropZone);
        AnimationHelper.PlayAppearAnimation(DropZone);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
    }

    private void DropZone_DragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = "Add creatives";
        e.DragUIOverride.IsCaptionVisible = true;
    }

    private async void DropZone_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        var items = await e.DataView.GetStorageItemsAsync();
        var paths = items
            .OfType<Windows.Storage.StorageFile>()
            .Select(f => f.Path)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();

        await ViewModel.AddFilesAsync(paths);
        AnimateCards();
    }

    private async void DropZone_Tapped(object sender, TappedRoutedEventArgs e) => await BrowseForImagesAsync();

    public void BrowseForImages() => _ = BrowseForImagesAsync();

    public async Task BrowseForImagesAsync()
    {
        var picker = new FileOpenPicker();
        var hwnd = App.MainAppWindow is null
            ? IntPtr.Zero
            : WindowNative.GetWindowHandle(App.MainAppWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        picker.ViewMode = PickerViewMode.Thumbnail;
        picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");
        picker.FileTypeFilter.Add(".mp4");
        picker.FileTypeFilter.Add(".mov");
        picker.FileTypeFilter.Add(".m4v");
        picker.FileTypeFilter.Add(".wmv");

        var files = await picker.PickMultipleFilesAsync();
        if (files is null || files.Count == 0)
        {
            return;
        }

        await ViewModel.AddFilesAsync(files.Select(f => f.Path));
        AnimateCards();
    }

    private async void UploadLogo_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        var hwnd = App.MainAppWindow is null
            ? IntPtr.Zero
            : WindowNative.GetWindowHandle(App.MainAppWindow);
        InitializeWithWindow.Initialize(picker, hwnd);
        picker.ViewMode = PickerViewMode.Thumbnail;
        picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");

        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }

        await ViewModel.AddBrandLogoAsync(file.Path);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: AdImageItem item })
        {
            ViewModel.RemoveImageCommand.Execute(item);
        }
    }

    private void AnimateCards()
    {
        AnimationHelper.ScaleTo(DropZone, 1f, 200);
    }
}
