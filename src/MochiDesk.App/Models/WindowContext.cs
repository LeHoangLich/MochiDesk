namespace MochiDesk.App.Models;

/// <summary>
/// Snapshot of the active foreground window captured on the local machine.
/// </summary>
public sealed record WindowContext(
    IntPtr WindowHandle,
    int ProcessId,
    string ProcessName,
    string WindowTitle,
    DateTimeOffset Timestamp);
