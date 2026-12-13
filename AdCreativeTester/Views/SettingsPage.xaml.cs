using AdCreativeTester.Helpers;
using AdCreativeTester.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AdCreativeTester.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; } = new();

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += SettingsPage_Loaded;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        AnimationHelper.AttachPressAnimation(Card);
        AnimationHelper.PlayAppearAnimation(Card);
        SyncKeyBoxes();
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.IsApiKeyVisible) or nameof(SettingsViewModel.ApiKey))
        {
            SyncKeyBoxes();
        }
    }

    private void SyncKeyBoxes()
    {
        if (ViewModel.IsApiKeyVisible)
        {
            ApiKeyBox.Visibility = Visibility.Collapsed;
            ApiKeyPlainBox.Visibility = Visibility.Visible;
        }
        else
        {
            ApiKeyPlainBox.Visibility = Visibility.Collapsed;
            ApiKeyBox.Visibility = Visibility.Visible;
            if (ApiKeyBox.Password != ViewModel.ApiKey)
            {
                ApiKeyBox.Password = ViewModel.ApiKey ?? string.Empty;
            }
        }
    }

    private void ApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.IsApiKeyVisible)
        {
            ViewModel.ApiKey = ApiKeyBox.Password;
        }
    }

    private void Reveal_Click(object sender, RoutedEventArgs e) => SyncKeyBoxes();
}
