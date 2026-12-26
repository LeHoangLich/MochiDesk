namespace MochiDesk.App.Models;

/// <summary>
/// Outcome recorded in the in-memory transparency log.
/// </summary>
public enum TransparencyLogAction
{
    Blocked,
    Classified,
    Whitelisted
}

/// <summary>
/// Single transparency log entry displayed to the user for privacy verification.
/// </summary>
public sealed record TransparencyLogEntry(
    DateTimeOffset Timestamp,
    TransparencyLogAction Action,
    string Summary,
    string? CategoryLabel = null);
