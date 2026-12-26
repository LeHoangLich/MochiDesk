using MochiDesk.App.Models;
using Timer = System.Timers.Timer;

namespace MochiDesk.App.Services;

/// <summary>
/// Orchestrates blocklist filtering, local classification, distraction timing,
/// focus session gating, and one-tap whitelisting without polling when working.
/// </summary>
public sealed class FocusTrackerService : IDisposable
{
    private readonly PrivacyBlocklist _blocklist;
    private readonly LocalContextClassifier _classifier;
    private readonly TransparencyLogService _logService;
    private readonly FocusSessionService? _sessionService;
    private readonly IAiContextResolver? _aiResolver;
    private readonly bool _requireActiveSession;
    private readonly Action<string>? _onPermanentWhitelistAdded;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Timer _distractionTimer;
    private readonly object _syncRoot = new();

    private CancellationTokenSource? _aiCts;
    private DateTimeOffset? _distractionStartedAt;
    private bool _distractionNotified;
    private bool _disposed;

    public FocusTrackerService(
        PrivacyBlocklist blocklist,
        LocalContextClassifier classifier,
        TransparencyLogService logService,
        TimeSpan? distractionThreshold = null,
        Func<DateTimeOffset>? clock = null,
        FocusSessionService? sessionService = null,
        bool requireActiveSession = false,
        Action<string>? onPermanentWhitelistAdded = null,
        IAiContextResolver? aiResolver = null)
    {
        _blocklist = blocklist ?? throw new ArgumentNullException(nameof(blocklist));
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));
        DistractionThreshold = distractionThreshold ?? TimeSpan.FromSeconds(10);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _sessionService = sessionService;
        _requireActiveSession = requireActiveSession;
        _onPermanentWhitelistAdded = onPermanentWhitelistAdded;
        _aiResolver = aiResolver;

        if (_requireActiveSession)
        {
            CurrentMood = PetMoodState.Idle;
        }

        if (_sessionService is not null)
        {
            _sessionService.SessionChanged += OnSessionChanged;
        }

        _distractionTimer = new Timer(1000)
        {
            AutoReset = true,
            Enabled = false
        };
        _distractionTimer.Elapsed += (_, _) => EvaluateDistractionTimer();
    }

    public event EventHandler<PetMoodState>? MoodChanged;
    public event EventHandler<WindowContext>? DistractionThresholdReached;

    public TimeSpan DistractionThreshold { get; private set; }
    public PetMoodState CurrentMood { get; private set; } = PetMoodState.Working;
    public bool IsPaused { get; private set; }
    public WindowContext? CurrentTrackedContext { get; private set; }
    public ActivityCategory? CurrentCategory { get; private set; }
    internal Task? PendingAiTask { get; private set; }

    public void SetDistractionThreshold(TimeSpan threshold)
    {
        if (threshold < TimeSpan.FromSeconds(5))
        {
            throw new ArgumentOutOfRangeException(nameof(threshold));
        }

        lock (_syncRoot)
        {
            DistractionThreshold = threshold;
        }
    }

    public void ProcessWindowContext(WindowContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        PetMoodState? moodToEmit = null;
        CancellationTokenSource? aiCtsToStart = null;
        string focusGoal = string.Empty;

        lock (_syncRoot)
        {
            if (_disposed || IsPaused)
            {
                return;
            }

            if (_requireActiveSession && _sessionService?.State != FocusSessionState.Running)
            {
                return;
            }

            CancelPendingAiInternal();

            if (_blocklist.IsBlocked(context))
            {
                _logService.RecordBlocked(context.Timestamp);
                CurrentTrackedContext = null;
                CurrentCategory = null;
                ResetDistractionTracking();
                moodToEmit = SetMoodInternal(PetMoodState.Working);
            }
            else
            {
                ClassificationResult result = _classifier.Classify(context);
                string label = result.IsWhitelisted
                    ? "Work (Whitelist)"
                    : result.Category.ToString();

                _logService.RecordEvaluated(context, label);
                CurrentTrackedContext = context;
                CurrentCategory = result.Category;

                if (result.Category == ActivityCategory.Distraction)
                {
                    _distractionStartedAt = _clock();
                    _distractionNotified = false;
                    _distractionTimer.Start();
                }
                else
                {
                    ResetDistractionTracking();
                    moodToEmit = SetMoodInternal(PetMoodState.Working);

                    if (result.Category == ActivityCategory.Ambiguous && _aiResolver is not null)
                    {
                        focusGoal = _sessionService?.GetSnapshot().Goal ?? string.Empty;
                        _aiCts = new CancellationTokenSource();
                        aiCtsToStart = _aiCts;
                    }
                }
            }
        }

        if (moodToEmit.HasValue)
        {
            MoodChanged?.Invoke(this, moodToEmit.Value);
        }

        if (aiCtsToStart is not null && _aiResolver is not null)
        {
            PendingAiTask = ResolveAmbiguousWithAiAsync(context, focusGoal, aiCtsToStart.Token);
        }
    }

    public void EvaluateDistractionTimer()
    {
        WindowContext? distractedContext = null;
        PetMoodState? moodToEmit = null;

        lock (_syncRoot)
        {
            if (_disposed || IsPaused || _distractionNotified || _distractionStartedAt is null)
            {
                return;
            }

            if (_requireActiveSession && _sessionService?.State != FocusSessionState.Running)
            {
                ResetDistractionTracking();
                return;
            }

            if (CurrentCategory != ActivityCategory.Distraction || CurrentTrackedContext is null)
            {
                ResetDistractionTracking();
                return;
            }

            if (_clock() - _distractionStartedAt.Value < DistractionThreshold)
            {
                return;
            }

            _distractionNotified = true;
            _distractionTimer.Stop();
            distractedContext = CurrentTrackedContext;
            moodToEmit = SetMoodInternal(PetMoodState.Distracted);
        }

        if (moodToEmit.HasValue)
        {
            MoodChanged?.Invoke(this, moodToEmit.Value);
        }

        if (distractedContext is not null)
        {
            DistractionThresholdReached?.Invoke(this, distractedContext);
        }
    }

    public void WhitelistCurrentWindow(bool permanent = false)
    {
        PetMoodState? moodToEmit;
        string? addedPermanentKey = null;

        lock (_syncRoot)
        {
            if (_disposed || CurrentTrackedContext is null)
            {
                return;
            }

            if (permanent)
            {
                addedPermanentKey = _classifier.AddPermanentWhitelist(CurrentTrackedContext);
            }
            else
            {
                _classifier.AddToSessionWhitelist(CurrentTrackedContext);
            }

            _logService.RecordWhitelisted(CurrentTrackedContext);
            CurrentCategory = ActivityCategory.Work;
            ResetDistractionTracking();
            moodToEmit = SetMoodInternal(GetDefaultActiveMoodInternal());
        }

        if (addedPermanentKey is not null)
        {
            _onPermanentWhitelistAdded?.Invoke(addedPermanentKey);
        }

        if (moodToEmit.HasValue)
        {
            MoodChanged?.Invoke(this, moodToEmit.Value);
        }
    }

    public void SetPaused(bool paused)
    {
        PetMoodState? moodToEmit;

        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            IsPaused = paused;
            if (paused)
            {
                ResetDistractionTracking();
                moodToEmit = SetMoodInternal(PetMoodState.Paused);
            }
            else
            {
                moodToEmit = SetMoodInternal(GetDefaultActiveMoodInternal());
            }
        }

        if (moodToEmit.HasValue)
        {
            MoodChanged?.Invoke(this, moodToEmit.Value);
        }
    }

    public void Dispose()
    {
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CancelPendingAiInternal();
            if (_sessionService is not null)
            {
                _sessionService.SessionChanged -= OnSessionChanged;
            }

            _distractionTimer.Stop();
            _distractionTimer.Dispose();
        }
    }

    private async Task ResolveAmbiguousWithAiAsync(WindowContext context, string focusGoal, CancellationToken cancellationToken)
    {
        if (_aiResolver is null)
        {
            return;
        }

        AiClassificationOutcome outcome;
        try
        {
            outcome = await _aiResolver.ResolveAmbiguousAsync(context, focusGoal, cancellationToken);
        }
        catch
        {
            return;
        }

        if (cancellationToken.IsCancellationRequested || outcome.UsedFallback)
        {
            return;
        }

        lock (_syncRoot)
        {
            if (_disposed || IsPaused || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (_requireActiveSession && _sessionService?.State != FocusSessionState.Running)
            {
                return;
            }

            if (CurrentTrackedContext?.WindowHandle != context.WindowHandle ||
                !string.Equals(CurrentTrackedContext.WindowTitle, context.WindowTitle, StringComparison.Ordinal))
            {
                return;
            }

            CurrentCategory = outcome.Category;
            if (outcome.Category == ActivityCategory.Distraction)
            {
                _distractionStartedAt = _clock();
                _distractionNotified = false;
                _distractionTimer.Start();
            }
        }
    }

    private void CancelPendingAiInternal()
    {
        if (_aiCts is null)
        {
            return;
        }

        try
        {
            _aiCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        _aiCts.Dispose();
        _aiCts = null;
    }

    private void OnSessionChanged(object? sender, FocusSessionSnapshot snapshot)
    {
        PetMoodState? moodToEmit;

        lock (_syncRoot)
        {
            if (_disposed || !_requireActiveSession)
            {
                return;
            }

            switch (snapshot.State)
            {
                case FocusSessionState.Running:
                    moodToEmit = SetMoodInternal(IsPaused ? PetMoodState.Paused : PetMoodState.Working);
                    break;
                case FocusSessionState.Paused:
                    ResetDistractionTracking();
                    moodToEmit = SetMoodInternal(PetMoodState.Paused);
                    break;
                case FocusSessionState.Idle:
                case FocusSessionState.Completed:
                    ResetDistractionTracking();
                    CurrentTrackedContext = null;
                    CurrentCategory = null;
                    moodToEmit = SetMoodInternal(PetMoodState.Idle);
                    break;
                default:
                    moodToEmit = null;
                    break;
            }
        }

        if (moodToEmit.HasValue)
        {
            MoodChanged?.Invoke(this, moodToEmit.Value);
        }
    }

    private PetMoodState GetDefaultActiveMoodInternal()
    {
        if (IsPaused)
        {
            return PetMoodState.Paused;
        }

        if (_requireActiveSession)
        {
            return _sessionService?.State switch
            {
                FocusSessionState.Running => PetMoodState.Working,
                FocusSessionState.Paused => PetMoodState.Paused,
                _ => PetMoodState.Idle
            };
        }

        return PetMoodState.Working;
    }

    private void ResetDistractionTracking()
    {
        _distractionStartedAt = null;
        _distractionNotified = false;
        _distractionTimer.Stop();
    }

    private PetMoodState? SetMoodInternal(PetMoodState targetMood)
    {
        if (CurrentMood == targetMood)
        {
            return null;
        }

        CurrentMood = targetMood;
        return targetMood;
    }
}
