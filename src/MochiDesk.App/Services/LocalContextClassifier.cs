using MochiDesk.App.Models;

namespace MochiDesk.App.Services;

/// <summary>
/// Local rule engine that classifies non-blocked windows into Work, Distraction, or Ambiguous,
/// with support for an in-session user whitelist ("Đang làm việc mà!").
/// </summary>
public sealed class LocalContextClassifier
{
    private static readonly HashSet<string> BrowserProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome",
        "msedge",
        "firefox",
        "brave",
        "opera",
        "vivaldi",
        "arc"
    };

    private static readonly string[] BrowserWorkKeywords =
    [
        "github",
        "gitlab",
        "stackoverflow",
        "localhost",
        "127.0.0.1",
        "figma",
        "notion",
        "jira",
        "confluence",
        "linear",
        "google docs",
        "google sheets",
        "google slides",
        "sharepoint",
        "trello",
        "asana",
        "learn.microsoft",
        "developer.mozilla",
        "chatgpt",
        "claude",
        "gemini",
        "azure",
        "aws"
    ];

    private static readonly string[] BrowserDistractionKeywords =
    [
        "facebook",
        "tiktok",
        "reddit",
        "instagram",
        "threads",
        "twitter",
        "x.com",
        "netflix",
        "shopee",
        "lazada",
        "tiki",
        "vnexpress",
        "kenh14",
        "24h.com",
        "tuoitre",
        "thanhnien",
        "zingnews",
        "cafef",
        "twitch",
        "bilibili",
        "9gag"
    ];

    private static readonly string[] BrowserAmbiguousKeywords =
    [
        "youtube",
        "medium",
        "substack",
        "quora",
        "pinterest",
        "wikipedia",
        "spotify"
    ];

    private static readonly HashSet<string> WorkDesktopProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "code",
        "devenv",
        "rider64",
        "idea64",
        "pycharm64",
        "webstorm64",
        "cursor",
        "windsurf",
        "winword",
        "excel",
        "powerpnt",
        "onenote",
        "outlook",
        "figma",
        "notion",
        "obsidian",
        "postman",
        "insomnia",
        "windowsterminal",
        "wt",
        "powershell",
        "pwsh",
        "cmd",
        "ssms",
        "dbeaver",
        "datagrip",
        "notepad++",
        "sublime_text",
        "acrobat"
    };

    private static readonly HashSet<string> DistractionDesktopProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "steam",
        "steamwebhelper",
        "epicgameslauncher",
        "riotclientservices",
        "leagueclient",
        "valorant",
        "netflix"
    };

    private readonly HashSet<string> _sessionWhitelist = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _permanentWhitelist = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _syncRoot = new();

    public void AddToSessionWhitelist(WindowContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string key = BuildWhitelistKey(context);
        lock (_syncRoot)
        {
            _sessionWhitelist.Add(key);
        }
    }

    public string AddPermanentWhitelist(WindowContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string key = BuildWhitelistKey(context);
        lock (_syncRoot)
        {
            _permanentWhitelist.Add(key);
        }

        return key;
    }

    public void LoadPermanentWhitelist(IEnumerable<string>? keys)
    {
        lock (_syncRoot)
        {
            _permanentWhitelist.Clear();
            if (keys is null)
            {
                return;
            }

            foreach (string key in keys)
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    _permanentWhitelist.Add(key.Trim());
                }
            }
        }
    }

    public bool RemovePermanentWhitelistKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        lock (_syncRoot)
        {
            return _permanentWhitelist.Remove(key.Trim());
        }
    }

    public IReadOnlyList<string> GetPermanentWhitelistKeys()
    {
        lock (_syncRoot)
        {
            return [.. _permanentWhitelist];
        }
    }

    public void ClearSessionWhitelist()
    {
        lock (_syncRoot)
        {
            _sessionWhitelist.Clear();
        }
    }

    public bool IsWhitelisted(WindowContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string key = BuildWhitelistKey(context);
        lock (_syncRoot)
        {
            return _sessionWhitelist.Contains(key) || _permanentWhitelist.Contains(key);
        }
    }

    public ClassificationResult Classify(WindowContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (IsWhitelisted(context))
        {
            return new ClassificationResult(ActivityCategory.Work, "Session whitelist", IsWhitelisted: true);
        }

        string processName = NormalizeProcessName(context.ProcessName);
        string title = context.WindowTitle ?? string.Empty;

        if (BrowserProcesses.Contains(processName))
        {
            return ClassifyBrowserTitle(title);
        }

        if (WorkDesktopProcesses.Contains(processName))
        {
            return new ClassificationResult(ActivityCategory.Work, $"Work app ({processName})");
        }

        if (DistractionDesktopProcesses.Contains(processName))
        {
            return new ClassificationResult(ActivityCategory.Distraction, $"Distraction app ({processName})");
        }

        return new ClassificationResult(ActivityCategory.Ambiguous, $"Unclassified app ({processName})");
    }

    private static ClassificationResult ClassifyBrowserTitle(string title)
    {
        if (ContainsAnyKeyword(title, BrowserWorkKeywords))
        {
            return new ClassificationResult(ActivityCategory.Work, "Browser work keyword");
        }

        if (ContainsAnyKeyword(title, BrowserDistractionKeywords))
        {
            return new ClassificationResult(ActivityCategory.Distraction, "Browser distraction keyword");
        }

        if (ContainsAnyKeyword(title, BrowserAmbiguousKeywords))
        {
            return new ClassificationResult(ActivityCategory.Ambiguous, "Browser ambiguous keyword");
        }

        return new ClassificationResult(ActivityCategory.Ambiguous, "Browser unclassified tab");
    }

    private static bool ContainsAnyKeyword(string title, string[] keywords)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        foreach (string keyword in keywords)
        {
            if (title.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string BuildWhitelistKey(WindowContext context)
    {
        string processName = NormalizeProcessName(context.ProcessName);
        string title = (context.WindowTitle ?? string.Empty).Trim();
        return $"{processName}|{title}";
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
