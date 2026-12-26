using MochiDesk.App.Services;

namespace MochiDesk.App.Models;

/// <summary>
/// Persistent user preferences stored locally under %LocalAppData%\MochiDesk\settings.json.
/// </summary>
public sealed class UserSettings
{
    public const int DefaultDistractionThresholdSeconds = 180;
    public const int MinDistractionThresholdSeconds = 10;
    public const int MaxDistractionThresholdSeconds = 3600;

    public string DeviceId { get; set; } = Guid.NewGuid().ToString("N");
    public TeaseLevel TeaseLevel { get; set; } = TeaseLevel.Friendly;
    public int DistractionThresholdSeconds { get; set; } = DefaultDistractionThresholdSeconds;
    public bool StartWithWindows { get; set; }
    public string? AiProxyEndpoint { get; set; }
    public double? PetWindowLeft { get; set; }
    public double? PetWindowTop { get; set; }
    public List<string> CustomBlockedProcesses { get; set; } = [];
    public List<string> CustomBlockedKeywords { get; set; } = [];
    public List<string> PermanentWhitelistKeys { get; set; } = [];

    public static UserSettings CreateDefault()
    {
        var settings = new UserSettings();
        settings.EnsureValidDefaults();
        return settings;
    }

    public void EnsureValidDefaults()
    {
        if (string.IsNullOrWhiteSpace(DeviceId))
        {
            DeviceId = Guid.NewGuid().ToString("N");
        }

        if (!Enum.IsDefined(TeaseLevel))
        {
            TeaseLevel = TeaseLevel.Friendly;
        }

        if (DistractionThresholdSeconds < MinDistractionThresholdSeconds ||
            DistractionThresholdSeconds > MaxDistractionThresholdSeconds)
        {
            DistractionThresholdSeconds = DefaultDistractionThresholdSeconds;
        }

        CustomBlockedProcesses ??= [];
        CustomBlockedKeywords ??= [];
        PermanentWhitelistKeys ??= [];
    }
}
