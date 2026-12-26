using MochiDesk.App.Models;
using MochiDesk.App.Services;
using MochiDesk.App.Views;

namespace MochiDesk.Tests;

public class DialogueAndViewsTests
{
    [Theory]
    [InlineData(TeaseLevel.Gentle)]
    [InlineData(TeaseLevel.Friendly)]
    [InlineData(TeaseLevel.Spicy)]
    public void DialogueRepository_ReturnsNonEmptyNonRepeatingLines(TeaseLevel level)
    {
        var repo = new DialogueRepository(new Random(42));

        Assert.True(DialogueRepository.GetLineCount(level) >= 15);

        string first = repo.GetNextDistractionLine(level);
        string second = repo.GetNextDistractionLine(level);

        Assert.False(string.IsNullOrWhiteSpace(first));
        Assert.False(string.IsNullOrWhiteSpace(second));
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void DialogueRepository_GetSessionCompletedLine_IncludesGoal()
    {
        var repo = new DialogueRepository(new Random(7));
        string line = repo.GetSessionCompletedLine("Hoàn thiện báo cáo quý");

        Assert.False(string.IsNullOrWhiteSpace(line));
        Assert.Contains("Hoàn thiện báo cáo quý", line);
    }

    [Fact]
    public void SpeechBubbleAndLogWindow_OperateCleanlyOnStaThread()
    {
        Exception? threadException = null;

        var staThread = new Thread(() =>
        {
            try
            {
                var bubble = new SpeechBubbleControl();
                Assert.Equal(System.Windows.Visibility.Collapsed, bubble.Visibility);

                bubble.ShowMessage("Đang lướt hơi lâu rồi nha!", showWhitelistButton: true);
                Assert.Equal(System.Windows.Visibility.Visible, bubble.Visibility);

                bubble.HideBubble();
                Assert.Equal(System.Windows.Visibility.Collapsed, bubble.Visibility);

                var logService = new TransparencyLogService();
                DateTimeOffset now = DateTimeOffset.UtcNow;
                logService.RecordBlocked(now);
                logService.RecordEvaluated(new WindowContext(new IntPtr(1), 10, "Code", "App.xaml", now.AddSeconds(1)), "Work");

                var logWindow = new LogWindow(logService);
                Assert.Equal(2, logWindow.DisplayedRowCount);

                logService.RecordBlocked(now.AddSeconds(2));
                Assert.Equal(3, logWindow.DisplayedRowCount);

                logWindow.Close();
            }
            catch (Exception ex)
            {
                threadException = ex;
            }
        });

        staThread.SetApartmentState(ApartmentState.STA);
        staThread.Start();
        staThread.Join();

        Assert.Null(threadException);
    }
}
