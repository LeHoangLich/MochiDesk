using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.Tests;

public class TitleSanitizerTests
{
    [Fact]
    public void Sanitize_RedactsEmailPhoneBankNumbersDocIdsUrlsAndTokens()
    {
        const string raw =
            "Hợp đồng HD-202601 của nguyen.van.a@company.vn SĐT 0912.345.678 " +
            "STK 19034567890123 https://portal.example.com/sign?token=secret123&user=abc " +
            "key=AIzaSyDummyKeyValue1234567890";

        string sanitized = TitleSanitizer.Sanitize(raw);

        Assert.DoesNotContain("nguyen.van.a@company.vn", sanitized);
        Assert.DoesNotContain("0912.345.678", sanitized);
        Assert.DoesNotContain("19034567890123", sanitized);
        Assert.DoesNotContain("secret123", sanitized);
        Assert.DoesNotContain("AIzaSyDummyKeyValue1234567890", sanitized);
        Assert.DoesNotContain("HD-202601", sanitized);
        Assert.Contains("portal.example.com", sanitized);
        Assert.Contains("[EMAIL]", sanitized);
        Assert.Contains("[PHONE]", sanitized);
        Assert.Contains("[NUMBER]", sanitized);
        Assert.Contains("[DOC_ID]", sanitized);
    }

    [Fact]
    public void Sanitize_PreservesNormalEducationalTitleAndTruncatesOver140Chars()
    {
        const string normal = "YouTube - Học C# WPF cho người mới 2026 (v2.0)";
        Assert.Equal(normal, TitleSanitizer.Sanitize(normal));

        string longTitle = new('A', 180);
        string truncated = TitleSanitizer.Sanitize(longTitle);
        Assert.Equal(TitleSanitizer.MaxSanitizedLength, truncated.Length);
        Assert.EndsWith("...", truncated);
    }

    [Fact]
    public void TransparencyLogService_RecordAiSent_StoresPayloadAndFiltersInGetAiSentEntries()
    {
        var logService = new TransparencyLogService();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        logService.RecordBlocked(now);
        logService.RecordAiSent(now.AddSeconds(1), "msedge", "YouTube - Học C#", "Code MochiDesk", "Work");

        IReadOnlyList<TransparencyLogEntry> aiEntries = logService.GetAiSentEntries();
        Assert.Single(aiEntries);
        Assert.Equal(TransparencyLogAction.AiSent, aiEntries[0].Action);
        Assert.Equal("AI → Work", aiEntries[0].CategoryLabel);
        Assert.Contains("YouTube - Học C#", aiEntries[0].Summary);
        Assert.Contains("Code MochiDesk", aiEntries[0].Summary);
    }
}
