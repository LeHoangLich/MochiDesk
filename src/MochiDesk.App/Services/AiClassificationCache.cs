using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MochiDesk.App.Models;

namespace MochiDesk.App.Services;

/// <summary>
/// Cached AI classification decision with UTC expiration.
/// </summary>
public sealed record AiCacheEntry(
    ActivityCategory Category,
    string Reason,
    DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Local JSON cache for AI classification results keyed by (processName, sanitizedTitle, focusGoal).
/// Reduces proxy calls and latency while respecting TTL expiration.
/// </summary>
public sealed class AiClassificationCache
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Dictionary<string, AiCacheEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeSpan _defaultTtl;
    private readonly Func<DateTimeOffset> _clock;
    private readonly int _maxEntries;
    private readonly object _syncRoot = new();

    public AiClassificationCache(
        string? directoryPath = null,
        TimeSpan? defaultTtl = null,
        Func<DateTimeOffset>? clock = null,
        int maxEntries = 500)
    {
        DirectoryPath = string.IsNullOrWhiteSpace(directoryPath)
            ? SettingsStore.GetDefaultDataDirectory()
            : directoryPath;
        CacheFilePath = Path.Combine(DirectoryPath, "ai-cache.json");
        _defaultTtl = defaultTtl ?? TimeSpan.FromDays(7);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _maxEntries = Math.Max(1, maxEntries);

        LoadFromDisk();
    }

    public string DirectoryPath { get; }
    public string CacheFilePath { get; }

    public int Count
    {
        get
        {
            lock (_syncRoot)
            {
                return _entries.Count;
            }
        }
    }

    public bool TryGet(string processName, string sanitizedTitle, string? focusGoal, out AiCacheEntry? entry)
    {
        string key = BuildKey(processName, sanitizedTitle, focusGoal);
        DateTimeOffset now = _clock();

        lock (_syncRoot)
        {
            if (_entries.TryGetValue(key, out AiCacheEntry? found))
            {
                if (found.ExpiresAtUtc > now)
                {
                    entry = found;
                    return true;
                }

                _entries.Remove(key);
                PersistInternal();
            }
        }

        entry = null;
        return false;
    }

    public void Set(string processName, string sanitizedTitle, string? focusGoal, ActivityCategory category, string reason)
    {
        string key = BuildKey(processName, sanitizedTitle, focusGoal);
        DateTimeOffset now = _clock();
        var entry = new AiCacheEntry(category, reason, now.Add(_defaultTtl));

        lock (_syncRoot)
        {
            _entries[key] = entry;
            TrimIfNeeded(now);
            PersistInternal();
        }
    }

    public void Clear()
    {
        lock (_syncRoot)
        {
            _entries.Clear();
            if (File.Exists(CacheFilePath))
            {
                File.Delete(CacheFilePath);
            }
        }
    }

    internal static string BuildKey(string? processName, string? sanitizedTitle, string? focusGoal)
    {
        string proc = (processName ?? string.Empty).Trim();
        if (proc.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            proc = proc[..^4];
        }

        string title = (sanitizedTitle ?? string.Empty).Trim();
        string goal = (focusGoal ?? string.Empty).Trim();
        return $"{proc}|{title}|{goal}";
    }

    private void LoadFromDisk()
    {
        if (!File.Exists(CacheFilePath))
        {
            return;
        }

        try
        {
            string json = File.ReadAllText(CacheFilePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return;
            }

            Dictionary<string, AiCacheEntry>? loaded =
                JsonSerializer.Deserialize<Dictionary<string, AiCacheEntry>>(json, JsonOptions);

            if (loaded is null)
            {
                return;
            }

            DateTimeOffset now = _clock();
            foreach ((string key, AiCacheEntry value) in loaded)
            {
                if (value.ExpiresAtUtc > now)
                {
                    _entries[key] = value;
                }
            }
        }
        catch
        {
            _entries.Clear();
        }
    }

    private void TrimIfNeeded(DateTimeOffset now)
    {
        List<string> expiredKeys = _entries
            .Where(kvp => kvp.Value.ExpiresAtUtc <= now)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (string key in expiredKeys)
        {
            _entries.Remove(key);
        }

        while (_entries.Count > _maxEntries)
        {
            string oldestKey = _entries
                .OrderBy(kvp => kvp.Value.ExpiresAtUtc)
                .First()
                .Key;
            _entries.Remove(oldestKey);
        }
    }

    private void PersistInternal()
    {
        Directory.CreateDirectory(DirectoryPath);
        string tempPath = $"{CacheFilePath}.tmp";
        string json = JsonSerializer.Serialize(_entries, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, CacheFilePath, overwrite: true);
    }
}
