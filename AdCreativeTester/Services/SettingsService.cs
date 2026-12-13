using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AdCreativeTester.Models;

namespace AdCreativeTester.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string AppDataDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AdCreativeTester");

    public static string SettingsPath { get; } = Path.Combine(AppDataDirectory, "settings.json");

    public AppSettings Load()
    {
        Directory.CreateDirectory(AppDataDirectory);

        if (!File.Exists(SettingsPath))
        {
            return new AppSettings();
        }

        var json = File.ReadAllText(SettingsPath);
        return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(AppDataDirectory);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(SettingsPath, json);
    }

    public string? GetApiKeyPlaintext(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.OpenRouterApiKeyProtected))
        {
            return null;
        }

        try
        {
            var protectedBytes = Convert.FromBase64String(settings.OpenRouterApiKeyProtected);
            var plain = ProtectedData.Unprotect(protectedBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public void SetApiKey(AppSettings settings, string? plaintextKey)
    {
        if (string.IsNullOrWhiteSpace(plaintextKey))
        {
            settings.OpenRouterApiKeyProtected = string.Empty;
            return;
        }

        var bytes = Encoding.UTF8.GetBytes(plaintextKey.Trim());
        var protectedBytes = ProtectedData.Protect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
        settings.OpenRouterApiKeyProtected = Convert.ToBase64String(protectedBytes);
    }

    public bool HasApiKey(AppSettings settings) =>
        !string.IsNullOrWhiteSpace(GetApiKeyPlaintext(settings));
}
