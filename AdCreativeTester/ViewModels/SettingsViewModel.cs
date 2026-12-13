using AdCreativeTester.Models;
using AdCreativeTester.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Windows.System;

namespace AdCreativeTester.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settingsService = new();
    private readonly ScoringService _scoringService;

    public SettingsViewModel()
    {
        _scoringService = new ScoringService(_settingsService);
        LoadFromDisk();
    }

    [ObservableProperty] private string _apiKey = string.Empty;
    [ObservableProperty] private bool _isApiKeyVisible;
    [ObservableProperty] private string _mainModelId = "meta/muse-ember-1.1:free";
    [ObservableProperty] private string _fallbackModelId = "nvidia/nemotron-3.5-super-vl:free";
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasSavedKey;

    public string PasswordRevealLabel => IsApiKeyVisible ? "Hide key" : "Show key";

    public string DataFolderPath => SettingsService.AppDataDirectory;

    partial void OnIsApiKeyVisibleChanged(bool value) => OnPropertyChanged(nameof(PasswordRevealLabel));

    private void LoadFromDisk()
    {
        var settings = _settingsService.Load();
        MainModelId = string.IsNullOrWhiteSpace(settings.MainModelId)
            ? "meta/muse-ember-1.1:free"
            : settings.MainModelId;
        FallbackModelId = string.IsNullOrWhiteSpace(settings.FallbackModelId)
            ? "nvidia/nemotron-3.5-super-vl:free"
            : settings.FallbackModelId;

        var plain = _settingsService.GetApiKeyPlaintext(settings);
        HasSavedKey = !string.IsNullOrWhiteSpace(plain);
        ApiKey = plain ?? string.Empty;
        StatusMessage = HasSavedKey
            ? "Key loaded from local encrypted settings."
            : "Get a free OpenRouter key for scoring — stored only on this PC.";
    }

    [RelayCommand]
    private void ToggleApiKeyVisibility() => IsApiKeyVisible = !IsApiKeyVisible;

    [RelayCommand]
    private void Save()
    {
        Persist();
        StatusMessage = HasSavedKey
            ? "Saved. Key is encrypted with Windows DPAPI under LocalAppData."
            : "Saved models. No API key stored.";
    }

    private void Persist()
    {
        var settings = new AppSettings
        {
            MainModelId = MainModelId.Trim(),
            FallbackModelId = FallbackModelId.Trim()
        };
        _settingsService.SetApiKey(settings, ApiKey);
        _settingsService.Save(settings);
        HasSavedKey = _settingsService.HasApiKey(settings);
    }

    [RelayCommand]
    private void ClearApiKey()
    {
        ApiKey = string.Empty;
        Persist();
        StatusMessage = "API key cleared from this PC.";
    }

    [RelayCommand]
    private void ResetModelDefaults()
    {
        MainModelId = "meta/muse-ember-1.1:free";
        FallbackModelId = "nvidia/nemotron-3.5-super-vl:free";
        Persist();
        StatusMessage = "Restored default scoring model ids.";
    }

    [RelayCommand]
    private async Task OpenDataFolderAsync()
    {
        try
        {
            Directory.CreateDirectory(SettingsService.AppDataDirectory);
            await Launcher.LaunchFolderPathAsync(SettingsService.AppDataDirectory);
            StatusMessage = $"Opened {SettingsService.AppDataDirectory}";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        Persist();
        IsBusy = true;
        StatusMessage = "Testing OpenRouter scoring connection…";
        try
        {
            var (_, message) = await _scoringService.TestConnectionAsync();
            StatusMessage = message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
