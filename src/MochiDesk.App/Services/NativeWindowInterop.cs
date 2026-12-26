using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using MochiDesk.App.Models;

namespace MochiDesk.App.Services;

/// <summary>
/// Win32 interop helpers for event-driven foreground window tracking.
/// </summary>
internal static class NativeWindowInterop
{
    internal const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    internal const uint EVENT_OBJECT_NAMECHANGE = 0x800C;
    internal const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    internal const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
    internal const int OBJID_WINDOW = 0;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    internal delegate void WinEventDelegate(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime);

    [DllImport("user32.dll")]
    internal static extern IntPtr SetWinEventHook(
        uint eventMin,
        uint eventMax,
        IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(
        IntPtr hProcess,
        uint dwFlags,
        StringBuilder lpExeName,
        ref uint lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    internal static bool TryGetWindowContext(IntPtr hwnd, int ownProcessId, out WindowContext? context)
    {
        context = null;
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        _ = GetWindowThreadProcessId(hwnd, out uint rawProcessId);
        if (rawProcessId == 0 || rawProcessId == (uint)ownProcessId)
        {
            return false;
        }

        int processId = unchecked((int)rawProcessId);
        string windowTitle = ReadWindowTitle(hwnd);
        string processName = ReadProcessName(rawProcessId, processId);

        if (string.IsNullOrEmpty(processName))
        {
            return false;
        }

        context = new WindowContext(
            hwnd,
            processId,
            processName,
            windowTitle,
            DateTimeOffset.UtcNow);
        return true;
    }

    private static string ReadWindowTitle(IntPtr hwnd)
    {
        int length = GetWindowTextLength(hwnd);
        if (length <= 0)
        {
            return string.Empty;
        }

        var buffer = new StringBuilder(length + 1);
        int copied = GetWindowText(hwnd, buffer, buffer.Capacity);
        return copied > 0 ? buffer.ToString() : string.Empty;
    }

    private static string ReadProcessName(uint rawProcessId, int processId)
    {
        // QueryFullProcessImageName with PROCESS_QUERY_LIMITED_INFORMATION works for elevated processes too.
        IntPtr processHandle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, rawProcessId);
        if (processHandle != IntPtr.Zero)
        {
            try
            {
                uint size = 1024;
                var pathBuffer = new StringBuilder((int)size);
                if (QueryFullProcessImageName(processHandle, 0, pathBuffer, ref size) && size > 0)
                {
                    string name = Path.GetFileNameWithoutExtension(pathBuffer.ToString());
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        return name;
                    }
                }
            }
            finally
            {
                _ = CloseHandle(processHandle);
            }
        }

        try
        {
            using Process process = Process.GetProcessById(processId);
            return process.ProcessName;
        }
        catch
        {
            return string.Empty;
        }
    }
}
