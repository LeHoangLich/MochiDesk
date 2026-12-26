using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.Tests;

public class PrivacyBlocklistTests
{
    [Theory]
    [InlineData("Zalo", "Chat với Nguyễn Văn A")]
    [InlineData("Telegram.exe", "Nhóm nội bộ")]
    [InlineData("Discord", "General Voice")]
    [InlineData("Bitwarden", "Vault Unlocked")]
    [InlineData("1Password", "Master Password")]
    [InlineData("KeePassXC", "Passwords.kdbx")]
    public void IsBlocked_SensitiveProcess_ReturnsTrue(string processName, string windowTitle)
    {
        var blocklist = new PrivacyBlocklist();

        Assert.True(blocklist.IsBlocked(processName, windowTitle));
    }

    [Theory]
    [InlineData("chrome", "New Incognito Tab - Google Chrome")]
    [InlineData("chrome", "Tab ẩn danh mới - Google Chrome")]
    [InlineData("msedge", "InPrivate - Microsoft Edge")]
    [InlineData("firefox", "Mozilla Firefox Private Browsing")]
    [InlineData("chrome", "Zalo Web - Đăng nhập")]
    [InlineData("msedge", "Messenger | Facebook")]
    [InlineData("chrome", "Vietcombank Digibank - Chuyển khoản")]
    public void IsBlocked_IncognitoOrSensitiveWebTitle_ReturnsTrue(string processName, string windowTitle)
    {
        var blocklist = new PrivacyBlocklist();

        Assert.True(blocklist.IsBlocked(processName, windowTitle));
    }

    [Theory]
    [InlineData("Code", "Program.cs - MochiDesk - Visual Studio Code")]
    [InlineData("WINWORD", "Bao_Cao_Quy_4.docx - Word")]
    [InlineData("msedge", "YouTube - Nhạc Lofi học bài")]
    public void IsBlocked_NormalWorkOrAmbiguousWindow_ReturnsFalse(string processName, string windowTitle)
    {
        var blocklist = new PrivacyBlocklist();

        Assert.False(blocklist.IsBlocked(processName, windowTitle));
    }

    [Fact]
    public void AddBlockedProcessAndKeyword_SupportsCustomEntries()
    {
        var blocklist = new PrivacyBlocklist();

        Assert.False(blocklist.IsBlocked("MySecretApp", "Báo cáo lương nội bộ"));

        blocklist.AddBlockedProcess("MySecretApp.exe");
        Assert.True(blocklist.IsBlocked("MySecretApp", "Bất kỳ tiêu đề nào"));

        blocklist.AddBlockedKeyword("Bảng lương");
        Assert.True(blocklist.IsBlocked("EXCEL", "Bảng lương tháng 12.xlsx"));
    }

    [Fact]
    public void TransparencyLogService_RecordBlocked_RedactsSensitiveDetailsAndRespectsRingBuffer()
    {
        var logService = new TransparencyLogService(maxEntries: 2);
        var now = DateTimeOffset.UtcNow;

        var blockedEntry = logService.RecordBlocked(now);
        Assert.Equal(TransparencyLogAction.Blocked, blockedEntry.Action);
        Assert.Equal(TransparencyLogService.RedactedBlockedMessage, blockedEntry.Summary);
        Assert.DoesNotContain("Zalo", blockedEntry.Summary, StringComparison.OrdinalIgnoreCase);

        var workContext = new WindowContext(new IntPtr(1), 100, "Code", "App.xaml.cs", now.AddSeconds(1));
        var secondWorkContext = new WindowContext(new IntPtr(2), 101, "WINWORD", "Spec.docx", now.AddSeconds(2));

        logService.RecordEvaluated(workContext, "Work");
        logService.RecordWhitelisted(secondWorkContext);

        IReadOnlyList<TransparencyLogEntry> entries = logService.GetEntries();
        Assert.Equal(2, entries.Count);
        Assert.Equal(TransparencyLogAction.Whitelisted, entries[0].Action);
        Assert.Equal(TransparencyLogAction.Classified, entries[1].Action);
        Assert.DoesNotContain(entries, e => e.Action == TransparencyLogAction.Blocked);
    }
}
