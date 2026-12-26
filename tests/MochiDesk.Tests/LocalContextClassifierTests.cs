using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.Tests;

public class LocalContextClassifierTests
{
    [Theory]
    [InlineData("Code", "App.xaml.cs - MochiDesk - Visual Studio Code")]
    [InlineData("WINWORD", "Bao_Cao_Quy.docx - Word")]
    [InlineData("EXCEL", "Doanh_Thu.xlsx - Excel")]
    [InlineData("POWERPNT", "PitchDeck.pptx - PowerPoint")]
    [InlineData("msedge", "Pull Request #4 - GitHub - Microsoft Edge")]
    [InlineData("chrome", "localhost:5000 - Swagger UI - Google Chrome")]
    public void Classify_WorkAppsAndTabs_ReturnsWork(string processName, string windowTitle)
    {
        var classifier = new LocalContextClassifier();
        var context = new WindowContext(new IntPtr(10), 100, processName, windowTitle, DateTimeOffset.UtcNow);

        ClassificationResult result = classifier.Classify(context);

        Assert.Equal(ActivityCategory.Work, result.Category);
        Assert.False(result.IsWhitelisted);
    }

    [Theory]
    [InlineData("chrome", "Facebook - Google Chrome")]
    [InlineData("msedge", "TikTok - Make Your Day")]
    [InlineData("firefox", "r/programming - Reddit")]
    [InlineData("steam", "Steam")]
    public void Classify_DistractionAppsAndTabs_ReturnsDistraction(string processName, string windowTitle)
    {
        var classifier = new LocalContextClassifier();
        var context = new WindowContext(new IntPtr(11), 101, processName, windowTitle, DateTimeOffset.UtcNow);

        ClassificationResult result = classifier.Classify(context);

        Assert.Equal(ActivityCategory.Distraction, result.Category);
    }

    [Theory]
    [InlineData("chrome", "YouTube - Nhạc tập trung")]
    [InlineData("msedge", "Trang chủ - Tab mới")]
    [InlineData("UnknownApp", "Cửa sổ lạ")]
    public void Classify_AmbiguousWindows_ReturnsAmbiguous(string processName, string windowTitle)
    {
        var classifier = new LocalContextClassifier();
        var context = new WindowContext(new IntPtr(12), 102, processName, windowTitle, DateTimeOffset.UtcNow);

        ClassificationResult result = classifier.Classify(context);

        Assert.Equal(ActivityCategory.Ambiguous, result.Category);
    }

    [Fact]
    public void SessionWhitelist_OverridesDistractionToWork()
    {
        var classifier = new LocalContextClassifier();
        var context = new WindowContext(new IntPtr(13), 103, "chrome", "Facebook Ads Manager - Google Chrome", DateTimeOffset.UtcNow);

        Assert.Equal(ActivityCategory.Distraction, classifier.Classify(context).Category);

        classifier.AddToSessionWhitelist(context);
        ClassificationResult whitelistedResult = classifier.Classify(context);

        Assert.Equal(ActivityCategory.Work, whitelistedResult.Category);
        Assert.True(whitelistedResult.IsWhitelisted);
    }

    [Fact]
    public void FocusTrackerService_DistractionThresholdAndWhitelist_BehavesCorrectly()
    {
        DateTimeOffset fakeNow = new(2026, 12, 26, 8, 30, 0, TimeSpan.Zero);
        var blocklist = new PrivacyBlocklist();
        var classifier = new LocalContextClassifier();
        var logService = new TransparencyLogService();

        using var tracker = new FocusTrackerService(
            blocklist,
            classifier,
            logService,
            distractionThreshold: TimeSpan.FromSeconds(10),
            clock: () => fakeNow);

        WindowContext? notifiedContext = null;
        tracker.DistractionThresholdReached += (_, ctx) => notifiedContext = ctx;

        var distraction = new WindowContext(new IntPtr(20), 200, "chrome", "TikTok - Video giải trí", fakeNow);
        tracker.ProcessWindowContext(distraction);

        // Before threshold: still Working and no notification yet.
        fakeNow = fakeNow.AddSeconds(5);
        tracker.EvaluateDistractionTimer();
        Assert.Equal(PetMoodState.Working, tracker.CurrentMood);
        Assert.Null(notifiedContext);

        // At threshold: transitions to Distracted and fires notification once.
        fakeNow = fakeNow.AddSeconds(5);
        tracker.EvaluateDistractionTimer();
        Assert.Equal(PetMoodState.Distracted, tracker.CurrentMood);
        Assert.Equal(distraction, notifiedContext);

        // Clicking "Đang làm việc mà!" restores Working and logs whitelist.
        tracker.WhitelistCurrentWindow();
        Assert.Equal(PetMoodState.Working, tracker.CurrentMood);
        Assert.Equal(ActivityCategory.Work, tracker.CurrentCategory);
        Assert.Equal(TransparencyLogAction.Whitelisted, logService.GetEntries()[0].Action);
    }

    [Fact]
    public void FocusTrackerService_BlockedWindowAndPause_RespectsPrivacyAndState()
    {
        DateTimeOffset fakeNow = new(2026, 12, 26, 8, 35, 0, TimeSpan.Zero);
        var blocklist = new PrivacyBlocklist();
        var classifier = new LocalContextClassifier();
        var logService = new TransparencyLogService();

        using var tracker = new FocusTrackerService(
            blocklist,
            classifier,
            logService,
            distractionThreshold: TimeSpan.FromSeconds(10),
            clock: () => fakeNow);

        var blocked = new WindowContext(new IntPtr(30), 300, "Zalo", "Chat bí mật", fakeNow);
        tracker.ProcessWindowContext(blocked);

        Assert.Null(tracker.CurrentTrackedContext);
        Assert.Equal(PetMoodState.Working, tracker.CurrentMood);
        Assert.Equal(TransparencyLogService.RedactedBlockedMessage, logService.GetEntries()[0].Summary);

        tracker.SetPaused(true);
        Assert.True(tracker.IsPaused);
        Assert.Equal(PetMoodState.Paused, tracker.CurrentMood);

        tracker.SetPaused(false);
        Assert.False(tracker.IsPaused);
        Assert.Equal(PetMoodState.Working, tracker.CurrentMood);
    }
}
