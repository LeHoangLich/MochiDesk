namespace MochiDesk.App.Models;

/// <summary>
/// Local rule-based classification for non-blocked active windows.
/// </summary>
public enum ActivityCategory
{
    Work,
    Distraction,
    Ambiguous
}

/// <summary>
/// Visual mood state of the desktop pet.
/// </summary>
public enum PetMoodState
{
    Idle,
    Working,
    Paused,
    Distracted
}

/// <summary>
/// Result returned by the local context classifier.
/// </summary>
public sealed record ClassificationResult(
    ActivityCategory Category,
    string Reason,
    bool IsWhitelisted = false);
