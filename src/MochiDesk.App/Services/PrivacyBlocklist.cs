using MochiDesk.App.Models;

namespace MochiDesk.App.Services;

/// <summary>
/// Local-first privacy blocklist that rejects sensitive messaging, banking, password manager,
/// and private/incognito browsing windows before any logging or classification occurs.
/// </summary>
public sealed class PrivacyBlocklist
{
    private static readonly string[] DefaultBlockedProcesses =
    [
        "zalo",
        "messenger",
        "telegram",
        "discord",
        "whatsapp",
        "viber",
        "skype",
        "signal",
        "slack",
        "teams",
        "ms-teams",
        "1password",
        "bitwarden",
        "keepass",
        "keepassxc",
        "lastpass",
        "dashlane",
        "enpass",
        "roboform"
    ];

    private static readonly string[] DefaultBlockedKeywords =
    [
        "incognito",
        "ẩn danh",
        "inprivate",
        "private browsing",
        "duyệt web riêng tư",
        "tab ẩn danh",
        "cửa sổ ẩn danh",
        "zalo web",
        "messenger",
        "telegram web",
        "internet banking",
        "mobile banking",
        "vietcombank",
        "techcombank",
        "mbbank",
        "acb",
        "bidv",
        "vietinbank",
        "tpbank",
        "vpbank",
        "momo",
        "zalopay",
        "1password",
        "bitwarden",
        "lastpass"
    ];

    private readonly HashSet<string> _blockedProcesses;
    private readonly List<string> _blockedKeywords;
    private readonly object _syncRoot = new();

    public PrivacyBlocklist()
    {
        _blockedProcesses = new HashSet<string>(DefaultBlockedProcesses, StringComparer.OrdinalIgnoreCase);
        _blockedKeywords = [.. DefaultBlockedKeywords];
    }

    public IReadOnlyCollection<string> BlockedProcesses
    {
        get
        {
            lock (_syncRoot)
            {
                return [.. _blockedProcesses];
            }
        }
    }

    public IReadOnlyList<string> BlockedKeywords
    {
        get
        {
            lock (_syncRoot)
            {
                return [.. _blockedKeywords];
            }
        }
    }

    public bool IsBlocked(WindowContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return IsBlocked(context.ProcessName, context.WindowTitle);
    }

    public bool IsBlocked(string? processName, string? windowTitle)
    {
        string normalizedProcess = NormalizeProcessName(processName);
        string title = windowTitle ?? string.Empty;

        lock (_syncRoot)
        {
            if (!string.IsNullOrEmpty(normalizedProcess) && _blockedProcesses.Contains(normalizedProcess))
            {
                return true;
            }

            if (title.Length > 0)
            {
                foreach (string keyword in _blockedKeywords)
                {
                    if (title.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    public void AddBlockedProcess(string processName)
    {
        string normalized = NormalizeProcessName(processName);
        if (string.IsNullOrEmpty(normalized))
        {
            return;
        }

        lock (_syncRoot)
        {
            _blockedProcesses.Add(normalized);
        }
    }

    public void AddBlockedKeyword(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return;
        }

        string trimmed = keyword.Trim();
        lock (_syncRoot)
        {
            if (!_blockedKeywords.Any(existing => string.Equals(existing, trimmed, StringComparison.OrdinalIgnoreCase)))
            {
                _blockedKeywords.Add(trimmed);
            }
        }
    }

    private static string NormalizeProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return string.Empty;
        }

        string trimmed = processName.Trim();
        return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^4]
            : trimmed;
    }
}
