using System.IO;
using Microsoft.Win32;
using MochiDesk.App.Models;
using MochiDesk.App.Services;
using MochiDesk.App.Views;

namespace MochiDesk.Tests;

public class StartupRegistrationTests
{
    [Fact]
    public void StartupRegistrationService_TogglesRegistryValueOnIsolatedTestSubKey()
    {
        string testSubKey = $@"Software\MochiDesk_Test_{Guid.NewGuid():N}";
        var service = new StartupRegistrationService(testSubKey, "MochiDeskTest");

        try
        {
            Assert.False(service.IsEnabled());

            service.SetEnabled(true, @"C:\Program Files\MochiDesk\MochiDesk.exe");
            Assert.True(service.IsEnabled());

            service.SetEnabled(false);
            Assert.False(service.IsEnabled());
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(testSubKey, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void FocusSessionPopoverAndPrivacyCenterWindow_InitializeAndCloseCleanly_OnStaThread()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "MochiDeskUiTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        Exception? threadException = null;

        try
        {
            var staThread = new Thread(() =>
            {
                try
                {
                    using var sessionService = new FocusSessionService();
                    var popover = new FocusSessionPopover(sessionService);
                    popover.Close();

                    var store = new SettingsStore(tempDir);
                    UserSettings settings = store.Load();
                    var privacyWindow = new PrivacyCenterWindow(
                        settings,
                        store,
                        new PrivacyBlocklist(),
                        new LocalContextClassifier(),
                        new TransparencyLogService());
                    privacyWindow.Close();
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
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
