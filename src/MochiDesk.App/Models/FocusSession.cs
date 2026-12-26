namespace MochiDesk.App.Models;

/// <summary>
/// Lifecycle state of an active focus session.
/// </summary>
public enum FocusSessionState
{
    Idle,
    Running,
    Paused,
    Completed
}

/// <summary>
/// Immutable snapshot of the current focus session state.
/// </summary>
public sealed record FocusSessionSnapshot(
    FocusSessionState State,
    string Goal,
    TimeSpan PlannedDuration,
    TimeSpan Remaining,
    DateTimeOffset? StartedAtUtc);
