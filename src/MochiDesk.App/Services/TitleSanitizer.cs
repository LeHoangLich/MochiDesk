using System.Text.RegularExpressions;

namespace MochiDesk.App.Services;

/// <summary>
/// Sanitizes window titles locally using compiled Regex rules with timeouts
/// before any ambiguous title leaves the device for AI classification.
/// </summary>
public static class TitleSanitizer
{
    public const int MaxSanitizedLength = 140;

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);

    private static readonly Regex UrlRegex = new(
        @"https?://[^\s\)\]>""']+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase,
        RegexTimeout);

    private static readonly Regex SecretKeyRegex = new(
        @"\b(?:AIza[0-9A-Za-z\-_]{20,}|gh[pousr]_[0-9A-Za-z]{20,}|sk-[0-9A-Za-z\-_]{16,}|sk_[0-9A-Za-z\-_]{16,})\b|(?:token|api[_-]?key|secret|password|passwd|auth)\s*[:=]\s*[^\s&;]+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase,
        RegexTimeout);

    private static readonly Regex EmailRegex = new(
        @"[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex DocumentIdRegex = new(
        @"\b(?:H[DĐ]|INV|MST|CCCD|CMND)[-_/]?\d[\dA-Za-z\-_/]{3,}\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase,
        RegexTimeout);

    private static readonly Regex PhoneRegex = new(
        @"(?:\+?84|0)(?:[\s.\-]?\d){8,10}\b|\+\d{1,3}[\s.\-]?\(?\d{2,4}\)?(?:[\s.\-]?\d){5,9}\b",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex LongNumberRegex = new(
        @"\b(?:\d[\s\-]?){8,}\d\b",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex WhitespaceRegex = new(
        @"\s+",
        RegexOptions.Compiled,
        RegexTimeout);

    public static string Sanitize(string? rawTitle)
    {
        if (string.IsNullOrWhiteSpace(rawTitle))
        {
            return string.Empty;
        }

        string result = rawTitle;

        // Strip full URLs down to host only so path/query tokens are never sent.
        result = UrlRegex.Replace(result, match =>
        {
            if (Uri.TryCreate(match.Value, UriKind.Absolute, out Uri? uri) && !string.IsNullOrWhiteSpace(uri.Host))
            {
                return uri.Host;
            }

            return "[URL]";
        });

        result = SecretKeyRegex.Replace(result, "[SECRET]");
        result = EmailRegex.Replace(result, "[EMAIL]");
        result = DocumentIdRegex.Replace(result, "[DOC_ID]");
        result = PhoneRegex.Replace(result, "[PHONE]");
        result = LongNumberRegex.Replace(result, "[NUMBER]");
        result = WhitespaceRegex.Replace(result, " ").Trim();

        if (result.Length > MaxSanitizedLength)
        {
            result = result[..(MaxSanitizedLength - 3)].TrimEnd() + "...";
        }

        return result;
    }
}
