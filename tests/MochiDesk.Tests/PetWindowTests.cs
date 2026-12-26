using MochiDesk.App.Models;
using MochiDesk.App.Views;

namespace MochiDesk.Tests;

public class PetWindowTests
{
    [Fact]
    public void PetWindow_InitializesOverlayPropertiesAndMoodStates_OnStaThread()
    {
        Exception? threadException = null;

        var staThread = new Thread(() =>
        {
            try
            {
                var window = new PetWindow();
                Assert.True(window.AllowsTransparency);
                Assert.True(window.Topmost);
                Assert.False(window.ShowActivated);
                Assert.False(window.ShowInTaskbar);

                window.SetMood(PetMoodState.Working);
                window.SetMood(PetMoodState.Paused);
                window.SetMood(PetMoodState.Distracted);
                window.SetPausedMenuState(true);
                window.SetPausedMenuState(false);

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
