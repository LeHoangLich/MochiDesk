using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MochiDesk.App.Models;

namespace MochiDesk.App.Services;

/// <summary>
/// Thread-safe, atomic JSON persistence for UserSettings in %LocalAppData%\MochiDesk\.
/// Automatically recovers to defaults if the file is missing or corrupted.
/// </summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _syncRoot = new();

    public SettingsStore(string? directoryPath = null)
    {
        DirectoryPath = string.IsNullOrWhiteSpace(directoryPath)
            ? GetDefaultDataDirectory()
            : directoryPath;
        SettingsFilePath = Path.Combine(DirectoryPath, "settings.json");
    }

    public string DirectoryPath { get; }
    public string SettingsFilePath { get; }

    public static string GetDefaultDataDirectory()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "MochiDesk");
    }

    public UserSettings Load()
    {
        lock (_syncRoot)
        {
            if (!File.Exists(SettingsFilePath))
            {
                UserSettings created = UserSettings.CreateDefault();
                SaveInternal(created);
                return created;
            }

            try
            {
                string json = File.ReadAllText(SettingsFilePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    UserSettings recovered = UserSettings.CreateDefault();
                    SaveInternal(recovered);
                    return recovered;
                }

                UserSettings? parsed = JsonSerializer.Deserialize<UserSettings>(json, JsonOptions);
                if (parsed is null)
                {
                    UserSettings recovered = UserSettings.CreateDefault();
                    SaveInternal(recovered);
                    return recovered;
                }

                parsed.EnsureValidDefaults();
                return parsed;
            }
            catch
            {
                UserSettings recovered = UserSettings.CreateDefault();
                SaveInternal(recovered);
                return recovered;
            }
        }
    }

    public void Save(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.EnsureValidDefaults();

        lock (_syncRoot)
        {
            SaveInternal(settings);
        }
    }

    private void SaveInternal(UserSettings settings)
    {
        Directory.CreateDirectory(DirectoryPath);
        string tempPath = $"{SettingsFilePath}.tmp";
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, SettingsFilePath, overwrite: true);
    }
}
