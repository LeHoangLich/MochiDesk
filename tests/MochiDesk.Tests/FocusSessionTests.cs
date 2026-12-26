using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.Tests;

public class FocusSessionTests
{
    [Fact]
    public void FocusSessionService_LifecycleTransitionsAndCompletesCleanly()
    {
        DateTimeOffset fakeNow = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
        using var sessionService = new FocusSessionService(() => fakeNow);

        FocusSessionSnapshot? completedSnapshot = null;
        sessionService.SessionCompleted += (_, snap) => completedSnapshot = snap;

        Assert.Equal(FocusSessionState.Idle, sessionService.State);

        sessionService.StartSession("Hoàn thiện báo cáo quý", TimeSpan.FromMinutes(25));
        Assert.Equal(FocusSessionState.Running, sessionService.State);

        fakeNow = fakeNow.AddMinutes(10);
        Assert.Equal(TimeSpan.FromMinutes(15), sessionService.GetSnapshot().Remaining);

        sessionService.PauseSession();
        Assert.Equal(FocusSessionState.Paused, sessionService.State);

        // Time passing while paused must not reduce remaining time.
        fakeNow = fakeNow.AddMinutes(5);
        Assert.Equal(TimeSpan.FromMinutes(15), sessionService.GetSnapshot().Remaining);

        sessionService.ResumeSession();
        Assert.Equal(FocusSessionState.Running, sessionService.State);

        fakeNow = fakeNow.AddMinutes(15);
        sessionService.Tick();

        Assert.Equal(FocusSessionState.Completed, sessionService.State);
        Assert.NotNull(completedSnapshot);
        Assert.Equal(TimeSpan.Zero, completedSnapshot.Remaining);

        sessionService.EndSession();
        Assert.Equal(FocusSessionState.Idle, sessionService.State);
    }

    [Fact]
    public void FocusTrackerService_WhenRequireActiveSession_IgnoresWindowsOutsideSessionAndUses3MinThreshold()
    {
        DateTimeOffset fakeNow = new(2026, 12, 26, 10, 20, 0, TimeSpan.Zero);
        using var sessionService = new FocusSessionService(() => fakeNow);
        var blocklist = new PrivacyBlocklist();
        var classifier = new LocalContextClassifier();
        var logService = new TransparencyLogService();

        using var tracker = new FocusTrackerService(
            blocklist,
            classifier,
            logService,
            distractionThreshold: TimeSpan.FromSeconds(180),
            clock: () => fakeNow,
            sessionService: sessionService,
            requireActiveSession: true);

        Assert.Equal(PetMoodState.Idle, tracker.CurrentMood);

        // Outside session: distraction must be ignored completely.
        var tiktok = new WindowContext(new IntPtr(1), 100, "chrome", "TikTok", fakeNow);
        tracker.ProcessWindowContext(tiktok);
        Assert.Equal(PetMoodState.Idle, tracker.CurrentMood);
        Assert.Empty(logService.GetEntries());

        // Start session -> Working; distraction before 180s does not trigger, at 180s triggers.
        sessionService.StartSession("Code MochiDesk", TimeSpan.FromMinutes(25));
        Assert.Equal(PetMoodState.Working, tracker.CurrentMood);

        tracker.ProcessWindowContext(tiktok);
        fakeNow = fakeNow.AddSeconds(120);
        tracker.EvaluateDistractionTimer();
        Assert.Equal(PetMoodState.Working, tracker.CurrentMood);

        fakeNow = fakeNow.AddSeconds(60);
        tracker.EvaluateDistractionTimer();
        Assert.Equal(PetMoodState.Distracted, tracker.CurrentMood);

        // Ending session returns pet to Idle.
        sessionService.EndSession();
        Assert.Equal(PetMoodState.Idle, tracker.CurrentMood);
    }

    [Fact]
    public void PersistentBlocklistAndWhitelist_SyncWithSettings()
    {
        var blocklist = new PrivacyBlocklist();
        blocklist.LoadCustomRules(["MyPrivateMessenger"], ["Mật khẩu nội bộ"]);

        Assert.True(blocklist.IsBlocked("MyPrivateMessenger", "Tin nhắn"));
        Assert.True(blocklist.IsBlocked("WINWORD", "File Mật khẩu nội bộ.docx"));
        Assert.False(blocklist.RemoveCustomProcess("Zalo")); // Default cannot be removed.
        Assert.True(blocklist.RemoveCustomProcess("MyPrivateMessenger"));

        var classifier = new LocalContextClassifier();
        var ctx = new WindowContext(new IntPtr(2), 200, "chrome", "Facebook Ads Manager", DateTimeOffset.UtcNow);
        string key = classifier.AddPermanentWhitelist(ctx);

        var reloadedClassifier = new LocalContextClassifier();
        reloadedClassifier.LoadPermanentWhitelist([key]);
        ClassificationResult result = reloadedClassifier.Classify(ctx);

        Assert.Equal(ActivityCategory.Work, result.Category);
        Assert.True(result.IsWhitelisted);
    }
}
