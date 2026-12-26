using System.Windows;
using MochiDesk.App.Models;
using MochiDesk.App.Services;
using MochiDesk.App.Views;

namespace MochiDesk.Tests;

public class FullscreenDetectorTests
{
    [Theory]
    [InlineData(2, true)]  // QUNS_BUSY
    [InlineData(3, true)]  // QUNS_RUNNING_D3D_FULL_SCREEN
    [InlineData(4, true)]  // QUNS_PRESENTATION_MODE
    [InlineData(1, false)] // QUNS_NOT_PRESENTABLE
    [InlineData(5, false)] // QUNS_ACCEPTS_NOTIFICATIONS
    public void IsFullscreenNotificationState_MapsCorrectly(int state, bool expected)
    {
        Assert.Equal(expected, FullscreenDetector.IsFullscreenNotificationState(state));
    }

    [Fact]
    public void IsFullscreenAppActive_DoesNotThrow()
    {
        var detector = new FullscreenDetector();
        _ = detector.IsFullscreenAppActive();
    }

    [Fact]
    public void PetWindow_SupportsAllFourMoodsAndClampsRestoredPosition_OnStaThread()
    {
        Exception? threadException = null;

        var staThread = new Thread(() =>
        {
            try
            {
                var window = new PetWindow();
                window.SetMood(PetMoodState.Idle);
                window.SetMood(PetMoodState.Working);
                window.SetMood(PetMoodState.Paused);
                window.SetMood(PetMoodState.Distracted);

                window.RestorePosition(-5000, 99999);
                Rect workArea = SystemParameters.WorkArea;
                Assert.InRange(window.Left, workArea.Left, Math.Max(workArea.Left, workArea.Right - window.Width));
                Assert.InRange(window.Top, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - window.Height));

                window.Close();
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
