using System.IO;
using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.Tests;

public sealed class SettingsAndCacheTests : IDisposable
{
    private readonly string _tempDir;

    public SettingsAndCacheTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "MochiDeskTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void SettingsStore_CreatesDefaultFileAndPersistsUpdates()
    {
        var store = new SettingsStore(_tempDir);
        UserSettings initial = store.Load();

        Assert.False(string.IsNullOrWhiteSpace(initial.DeviceId));
        Assert.Equal(TeaseLevel.Friendly, initial.TeaseLevel);
        Assert.Equal(180, initial.DistractionThresholdSeconds);
        Assert.True(File.Exists(store.SettingsFilePath));

        initial.TeaseLevel = TeaseLevel.Spicy;
        initial.DistractionThresholdSeconds = 240;
        initial.StartWithWindows = true;
        initial.PetWindowLeft = 1200;
        initial.PetWindowTop = 640;
        initial.CustomBlockedProcesses.Add("CustomChat");
        initial.PermanentWhitelistKeys.Add("chrome|YouTube - C# Tutorial");
        store.Save(initial);

        var reloadedStore = new SettingsStore(_tempDir);
        UserSettings reloaded = reloadedStore.Load();

        Assert.Equal(initial.DeviceId, reloaded.DeviceId);
        Assert.Equal(TeaseLevel.Spicy, reloaded.TeaseLevel);
        Assert.Equal(240, reloaded.DistractionThresholdSeconds);
        Assert.True(reloaded.StartWithWindows);
        Assert.Equal(1200, reloaded.PetWindowLeft);
        Assert.Equal(640, reloaded.PetWindowTop);
        Assert.Contains("CustomChat", reloaded.CustomBlockedProcesses);
        Assert.Contains("chrome|YouTube - C# Tutorial", reloaded.PermanentWhitelistKeys);
    }

    [Fact]
    public void SettingsStore_RecoversGracefullyFromCorruptedJson()
    {
        var store = new SettingsStore(_tempDir);
        File.WriteAllText(store.SettingsFilePath, "{ invalid json !!!");

        UserSettings recovered = store.Load();

        Assert.False(string.IsNullOrWhiteSpace(recovered.DeviceId));
        Assert.Equal(TeaseLevel.Friendly, recovered.TeaseLevel);
        Assert.Equal(180, recovered.DistractionThresholdSeconds);
    }

    [Fact]
    public void AiClassificationCache_PersistsAcrossInstancesAndRespectsFocusGoalAndTtl()
    {
        DateTimeOffset fakeNow = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
        var cache1 = new AiClassificationCache(_tempDir, TimeSpan.FromDays(7), () => fakeNow);

        cache1.Set("msedge", "YouTube - ASP.NET Core Tutorial", "Code backend", ActivityCategory.Work, "Technical tutorial");

        var cache2 = new AiClassificationCache(_tempDir, TimeSpan.FromDays(7), () => fakeNow.AddDays(1));
        Assert.True(cache2.TryGet("msedge.exe", "YouTube - ASP.NET Core Tutorial", "Code backend", out AiCacheEntry? hit));
        Assert.NotNull(hit);
        Assert.Equal(ActivityCategory.Work, hit.Category);

        // Different focusGoal must miss cache.
        Assert.False(cache2.TryGet("msedge", "YouTube - ASP.NET Core Tutorial", "Write sales report", out _));

        // After TTL expires, cache must evict and miss.
        var cacheExpired = new AiClassificationCache(_tempDir, TimeSpan.FromDays(7), () => fakeNow.AddDays(8));
        Assert.False(cacheExpired.TryGet("msedge", "YouTube - ASP.NET Core Tutorial", "Code backend", out _));
    }

    [Fact]
    public void AiClassificationCache_RecoversGracefullyFromCorruptedJson()
    {
        string cachePath = Path.Combine(_tempDir, "ai-cache.json");
        File.WriteAllText(cachePath, "not-json-at-all");

        var cache = new AiClassificationCache(_tempDir);

        Assert.Equal(0, cache.Count);
        Assert.False(cache.TryGet("msedge", "YouTube", "Goal", out _));
    }
}
