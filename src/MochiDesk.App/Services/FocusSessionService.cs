using MochiDesk.App.Models;
using Timer = System.Timers.Timer;

namespace MochiDesk.App.Services;

/// <summary>
/// Manages the Focus Session lifecycle (Idle -> Running -> Paused -> Completed)
/// and countdown timer. Only ticks while Running.
/// </summary>
public sealed class FocusSessionService : IDisposable
{
    private readonly Func<DateTimeOffset> _clock;
    private readonly Timer _countdownTimer;
    private readonly object _syncRoot = new();

    private FocusSessionState _state = FocusSessionState.Idle;
    private string _goal = string.Empty;
    private TimeSpan _plannedDuration = TimeSpan.Zero;
    private TimeSpan _remainingBeforeLastResume = TimeSpan.Zero;
    private DateTimeOffset? _startedAtUtc;
    private DateTimeOffset? _resumedAtUtc;
    private bool _disposed;

    public FocusSessionService(Func<DateTimeOffset>? clock = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _countdownTimer = new Timer(1000)
        {
            AutoReset = true,
            Enabled = false
        };
        _countdownTimer.Elapsed += (_, _) => Tick();
    }

    public event EventHandler<FocusSessionSnapshot>? SessionChanged;
    public event EventHandler<FocusSessionSnapshot>? SessionCompleted;

    public FocusSessionState State
    {
        get
        {
            lock (_syncRoot)
            {
                return _state;
            }
        }
    }

    public FocusSessionSnapshot GetSnapshot()
    {
        lock (_syncRoot)
        {
            return BuildSnapshotInternal();
        }
    }

    public void StartSession(string goal, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "Session duration must be positive.");
        }

        FocusSessionSnapshot snapshot;
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            DateTimeOffset now = _clock();
            _state = FocusSessionState.Running;
            _goal = string.IsNullOrWhiteSpace(goal) ? "Tập trung làm việc" : goal.Trim();
            _plannedDuration = duration;
            _remainingBeforeLastResume = duration;
            _startedAtUtc = now;
            _resumedAtUtc = now;
            _countdownTimer.Start();

            snapshot = BuildSnapshotInternal();
        }

        SessionChanged?.Invoke(this, snapshot);
    }

    public void PauseSession()
    {
        FocusSessionSnapshot? snapshot = null;
        lock (_syncRoot)
        {
            if (_disposed || _state != FocusSessionState.Running)
            {
                return;
            }

            _remainingBeforeLastResume = ComputeRemainingInternal();
            _resumedAtUtc = null;
            _state = FocusSessionState.Paused;
            _countdownTimer.Stop();
            snapshot = BuildSnapshotInternal();
        }

        SessionChanged?.Invoke(this, snapshot);
    }

    public void ResumeSession()
    {
        FocusSessionSnapshot? snapshot = null;
        lock (_syncRoot)
        {
            if (_disposed || _state != FocusSessionState.Paused)
            {
                return;
            }

            _resumedAtUtc = _clock();
            _state = FocusSessionState.Running;
            _countdownTimer.Start();
            snapshot = BuildSnapshotInternal();
        }

        SessionChanged?.Invoke(this, snapshot);
    }

    public void EndSession()
    {
        FocusSessionSnapshot? snapshot = null;
        lock (_syncRoot)
        {
            if (_disposed || _state == FocusSessionState.Idle)
            {
                return;
            }

            _countdownTimer.Stop();
            _state = FocusSessionState.Idle;
            _goal = string.Empty;
            _plannedDuration = TimeSpan.Zero;
            _remainingBeforeLastResume = TimeSpan.Zero;
            _startedAtUtc = null;
            _resumedAtUtc = null;
            snapshot = BuildSnapshotInternal();
        }

        SessionChanged?.Invoke(this, snapshot);
    }

    public void Tick()
    {
        FocusSessionSnapshot? completedSnapshot = null;
        FocusSessionSnapshot? changedSnapshot = null;

        lock (_syncRoot)
        {
            if (_disposed || _state != FocusSessionState.Running)
            {
                return;
            }

            TimeSpan remaining = ComputeRemainingInternal();
            if (remaining <= TimeSpan.Zero)
            {
                _remainingBeforeLastResume = TimeSpan.Zero;
                _resumedAtUtc = null;
                _state = FocusSessionState.Completed;
                _countdownTimer.Stop();
                completedSnapshot = BuildSnapshotInternal();
                changedSnapshot = completedSnapshot;
            }
            else
            {
                changedSnapshot = BuildSnapshotInternal();
            }
        }

        if (changedSnapshot is not null)
        {
            SessionChanged?.Invoke(this, changedSnapshot);
        }

        if (completedSnapshot is not null)
        {
            SessionCompleted?.Invoke(this, completedSnapshot);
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
            _countdownTimer.Stop();
            _countdownTimer.Dispose();
        }
    }

    private TimeSpan ComputeRemainingInternal()
    {
        if (_state != FocusSessionState.Running || _resumedAtUtc is null)
        {
            return _remainingBeforeLastResume;
        }

        TimeSpan elapsed = _clock() - _resumedAtUtc.Value;
        TimeSpan remaining = _remainingBeforeLastResume - elapsed;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    private FocusSessionSnapshot BuildSnapshotInternal() =>
        new(
            _state,
            _goal,
            _plannedDuration,
            ComputeRemainingInternal(),
            _startedAtUtc);
}
