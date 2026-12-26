using MochiDesk.App.Models;
using Timer = System.Timers.Timer;

namespace MochiDesk.App.Services;

/// <summary>
/// Orchestrates blocklist filtering, local classification, distraction timing,
/// and one-tap session whitelisting without polling when the user is working.
/// </summary>
public sealed class FocusTrackerService : IDisposable
{
    private readonly PrivacyBlocklist _blocklist;
    private readonly LocalContextClassifier _classifier;
    private readonly TransparencyLogService _logService;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Timer _distractionTimer;
    private readonly object _syncRoot = new();

    private DateTimeOffset? _distractionStartedAt;
    private bool _distractionNotified;
    private bool _disposed;

    public FocusTrackerService(
        PrivacyBlocklist blocklist,
        LocalContextClassifier classifier,
        TransparencyLogService logService,
        TimeSpan? distractionThreshold = null,
        Func<DateTimeOffset>? clock = null)
    {
        _blocklist = blocklist ?? throw new ArgumentNullException(nameof(blocklist));
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));
        DistractionThreshold = distractionThreshold ?? TimeSpan.FromSeconds(10);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);

        _distractionTimer = new Timer(1000)
        {
            AutoReset = true,
            Enabled = false
        };
        _distractionTimer.Elapsed += (_, _) => EvaluateDistractionTimer();
    }

    public event EventHandler<PetMoodState>? MoodChanged;
    public event EventHandler<WindowContext>? DistractionThresholdReached;

    public TimeSpan DistractionThreshold { get; }
    public PetMoodState CurrentMood { get; private set; } = PetMoodState.Working;
    public bool IsPaused { get; private set; }
    public WindowContext? CurrentTrackedContext { get; private set; }
    public ActivityCategory? CurrentCategory { get; private set; }

    public void ProcessWindowContext(WindowContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        PetMoodState? moodToEmit = null;

        lock (_syncRoot)
        {
            if (_disposed || IsPaused)
            {
                return;
            }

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
                }
            }
        }

        if (moodToEmit.HasValue)
        {
            MoodChanged?.Invoke(this, moodToEmit.Value);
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

    public void WhitelistCurrentWindow()
    {
        PetMoodState? moodToEmit;

        lock (_syncRoot)
        {
            if (_disposed || CurrentTrackedContext is null)
            {
                return;
            }

            _classifier.AddToSessionWhitelist(CurrentTrackedContext);
            _logService.RecordWhitelisted(CurrentTrackedContext);
            CurrentCategory = ActivityCategory.Work;
            ResetDistractionTracking();
            moodToEmit = SetMoodInternal(IsPaused ? PetMoodState.Paused : PetMoodState.Working);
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
                moodToEmit = SetMoodInternal(PetMoodState.Working);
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
            _distractionTimer.Stop();
            _distractionTimer.Dispose();
        }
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
