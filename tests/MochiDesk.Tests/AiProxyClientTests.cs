using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.Tests;

public sealed class AiProxyClientTests : IDisposable
{
    private readonly string _tempDir;

    public AiProxyClientTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "MochiDeskAiTests", Guid.NewGuid().ToString("N"));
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
    public async Task ResolveAmbiguousAsync_CacheHit_MakesZeroHttpRequests()
    {
        var cache = new AiClassificationCache(_tempDir);
        cache.Set("msedge", "YouTube - C# WPF Tutorial", "Code app", ActivityCategory.Work, "Cached tutorial");

        var logService = new TransparencyLogService();
        int callCount = 0;
        var handler = new StubHttpMessageHandler(_ =>
        {
            callCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        using var client = new AiProxyClient(cache, logService, "device-12345678", () => "https://proxy.example.com/classify", handler);
        var ctx = new WindowContext(new IntPtr(1), 10, "msedge", "YouTube - C# WPF Tutorial", DateTimeOffset.UtcNow);

        AiClassificationOutcome outcome = await client.ResolveAmbiguousAsync(ctx, "Code app");

        Assert.Equal(0, callCount);
        Assert.True(outcome.FromCache);
        Assert.False(outcome.UsedFallback);
        Assert.Equal(ActivityCategory.Work, outcome.Category);
    }

    [Fact]
    public async Task ResolveAmbiguousAsync_ProxySuccess_SanitizesPayloadCachesAndRecordsAiSentLog()
    {
        var cache = new AiClassificationCache(_tempDir);
        var logService = new TransparencyLogService();
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async req =>
        {
            capturedBody = await req.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"category\":\"Distraction\",\"reason\":\"Entertainment video\",\"remainingQuota\":29}", Encoding.UTF8, "application/json")
            };
        });

        using var client = new AiProxyClient(cache, logService, "device-12345678", () => "https://proxy.example.com/classify", handler);
        var ctx = new WindowContext(new IntPtr(2), 20, "chrome", "YouTube - Vlog của test@example.com 0912345678", DateTimeOffset.UtcNow);

        AiClassificationOutcome outcome = await client.ResolveAmbiguousAsync(ctx, "Write report");

        Assert.False(outcome.FromCache);
        Assert.False(outcome.UsedFallback);
        Assert.Equal(ActivityCategory.Distraction, outcome.Category);
        Assert.NotNull(capturedBody);
        Assert.DoesNotContain("test@example.com", capturedBody);
        Assert.DoesNotContain("0912345678", capturedBody);
        Assert.Single(logService.GetAiSentEntries());
    }

    [Fact]
    public async Task ResolveAmbiguousAsync_RateLimited429_FallsBackSilently()
    {
        var cache = new AiClassificationCache(_tempDir);
        var logService = new TransparencyLogService();
        var handler = new StubHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)));

        using var client = new AiProxyClient(cache, logService, "device-12345678", () => "https://proxy.example.com/classify", handler);
        var ctx = new WindowContext(new IntPtr(3), 30, "chrome", "YouTube - Funny Clips", DateTimeOffset.UtcNow);

        AiClassificationOutcome outcome = await client.ResolveAmbiguousAsync(ctx, "Code");

        Assert.True(outcome.UsedFallback);
        Assert.Equal(ActivityCategory.Ambiguous, outcome.Category);
        Assert.Empty(logService.GetAiSentEntries());
    }

    [Theory]
    [InlineData(typeof(HttpRequestException))]
    [InlineData(typeof(TaskCanceledException))]
    public async Task ResolveAmbiguousAsync_NetworkOrTimeoutError_FallsBackSilently(Type exceptionType)
    {
        var cache = new AiClassificationCache(_tempDir);
        var logService = new TransparencyLogService();
        var handler = new StubHttpMessageHandler(_ =>
        {
            Exception ex = (Exception)Activator.CreateInstance(exceptionType)!;
            return Task.FromException<HttpResponseMessage>(ex);
        });

        using var client = new AiProxyClient(cache, logService, "device-12345678", () => "https://proxy.example.com/classify", handler);
        var ctx = new WindowContext(new IntPtr(4), 40, "msedge", "YouTube - Live", DateTimeOffset.UtcNow);

        AiClassificationOutcome outcome = await client.ResolveAmbiguousAsync(ctx, "Work");

        Assert.True(outcome.UsedFallback);
        Assert.Equal(ActivityCategory.Ambiguous, outcome.Category);
    }

    [Fact]
    public async Task FocusTrackerService_WhenAiResolvesAmbiguousAsDistraction_TriggersThreshold()
    {
        DateTimeOffset fakeNow = new(2026, 12, 26, 10, 30, 0, TimeSpan.Zero);
        using var sessionService = new FocusSessionService(() => fakeNow);
        sessionService.StartSession("Code MochiDesk", TimeSpan.FromMinutes(25));

        var stubResolver = new StubAiResolver(new AiClassificationOutcome(ActivityCategory.Distraction, "Gaming video", false, false));
        using var tracker = new FocusTrackerService(
            new PrivacyBlocklist(),
            new LocalContextClassifier(),
            new TransparencyLogService(),
            distractionThreshold: TimeSpan.FromSeconds(180),
            clock: () => fakeNow,
            sessionService: sessionService,
            requireActiveSession: true,
            aiResolver: stubResolver);

        var youtube = new WindowContext(new IntPtr(5), 50, "msedge", "YouTube - Highlight", fakeNow);
        tracker.ProcessWindowContext(youtube);
        Assert.NotNull(tracker.PendingAiTask);
        await tracker.PendingAiTask!;

        Assert.Equal(ActivityCategory.Distraction, tracker.CurrentCategory);

        fakeNow = fakeNow.AddSeconds(180);
        tracker.EvaluateDistractionTimer();
        Assert.Equal(PetMoodState.Distracted, tracker.CurrentMood);
    }

    private sealed class StubAiResolver(AiClassificationOutcome outcome) : IAiContextResolver
    {
        public Task<AiClassificationOutcome> ResolveAmbiguousAsync(WindowContext context, string focusGoal, CancellationToken cancellationToken = default) =>
            Task.FromResult(outcome);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> asyncHandler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            asyncHandler(request);
    }
}
