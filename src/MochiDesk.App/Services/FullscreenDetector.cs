using System.Runtime.InteropServices;

namespace MochiDesk.App.Services;

public interface IFullscreenDetector
{
    bool IsFullscreenAppActive();
}

/// <summary>
/// Detects whether the user is currently in a fullscreen presentation, call, or D3D app
/// using Win32 SHQueryUserNotificationState so Mochi stays quiet during meetings.
/// </summary>
public sealed class FullscreenDetector : IFullscreenDetector
{
    private const int QunsBusy = 2;
    private const int QunsRunningD3dFullScreen = 3;
    private const int QunsPresentationMode = 4;

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int pquns);

    public bool IsFullscreenAppActive()
    {
        try
        {
            int hr = SHQueryUserNotificationState(out int state);
            return hr == 0 && IsFullscreenNotificationState(state);
        }
        catch
        {
            return false;
        }
    }

    internal static bool IsFullscreenNotificationState(int state) =>
        state is QunsBusy or QunsRunningD3dFullScreen or QunsPresentationMode;
}
