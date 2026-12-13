namespace AdCreativeTester.Models;

public sealed class AppSettings
{
    public string OpenRouterApiKeyProtected { get; set; } = string.Empty;

    public string MainModelId { get; set; } = "meta/muse-ember-1.1:free";

    public string FallbackModelId { get; set; } = "nvidia/nemotron-3.5-super-vl:free";
}
