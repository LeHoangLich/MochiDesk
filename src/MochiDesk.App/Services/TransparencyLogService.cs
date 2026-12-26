using MochiDesk.App.Models;

namespace MochiDesk.App.Services;

/// <summary>
/// Thread-safe in-memory ring buffer of transparency log entries.
/// Blocked windows are redacted by design: RecordBlocked does not accept process or title strings.
/// </summary>
public sealed class TransparencyLogService
{
    public const string RedactedBlockedMessage = "[Đã bỏ qua theo danh sách loại trừ]";

    private readonly int _maxEntries;
    private readonly LinkedList<TransparencyLogEntry> _entries = new();
    private readonly object _syncRoot = new();

    public TransparencyLogService(int maxEntries = 200)
    {
        _maxEntries = Math.Max(1, maxEntries);
    }

    public event EventHandler<TransparencyLogEntry>? EntryAdded;

    public TransparencyLogEntry RecordBlocked(DateTimeOffset timestamp)
    {
        var entry = new TransparencyLogEntry(
            timestamp,
            TransparencyLogAction.Blocked,
            RedactedBlockedMessage,
            "Bị chặn");

        Append(entry);
        return entry;
    }

    public TransparencyLogEntry RecordEvaluated(WindowContext context, string categoryLabel)
    {
        ArgumentNullException.ThrowIfNull(context);

        string titlePart = string.IsNullOrWhiteSpace(context.WindowTitle)
            ? "(không có tiêu đề)"
            : context.WindowTitle;

        var entry = new TransparencyLogEntry(
            context.Timestamp,
            TransparencyLogAction.Classified,
            $"{context.ProcessName} — {titlePart}",
            categoryLabel);

        Append(entry);
        return entry;
    }

    public TransparencyLogEntry RecordWhitelisted(WindowContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string titlePart = string.IsNullOrWhiteSpace(context.WindowTitle)
            ? "(không có tiêu đề)"
            : context.WindowTitle;

        var entry = new TransparencyLogEntry(
            DateTimeOffset.UtcNow,
            TransparencyLogAction.Whitelisted,
            $"{context.ProcessName} — {titlePart}",
            "Work (Whitelist)");

        Append(entry);
        return entry;
    }

    public IReadOnlyList<TransparencyLogEntry> GetEntries()
    {
        lock (_syncRoot)
        {
            return [.. _entries];
        }
    }

    public void Clear()
    {
        lock (_syncRoot)
        {
            _entries.Clear();
        }
    }

    private void Append(TransparencyLogEntry entry)
    {
        lock (_syncRoot)
        {
            _entries.AddFirst(entry);
            while (_entries.Count > _maxEntries)
            {
                _entries.RemoveLast();
            }
        }

        EntryAdded?.Invoke(this, entry);
    }
}
