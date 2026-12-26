using MochiDesk.App.Models;

namespace MochiDesk.App.Services;

/// <summary>
/// Event-driven monitor that tracks foreground window changes and active tab title updates via Win32 hooks.
/// </summary>
public sealed class ActiveWindowMonitor : IDisposable
{
    private readonly int _ownProcessId;
    private readonly NativeWindowInterop.WinEventDelegate _winEventCallback;
    private IntPtr _foregroundHook;
    private IntPtr _nameChangeHook;
    private WindowContext? _lastContext;
    private bool _disposed;

    public ActiveWindowMonitor()
    {
        _ownProcessId = Environment.ProcessId;
        // Keep a strong reference to the delegate so GC does not collect it while hooks are active.
        _winEventCallback = OnWinEvent;
    }

    public event EventHandler<WindowContext>? ActiveWindowChanged;

    public bool IsRunning => _foregroundHook != IntPtr.Zero || _nameChangeHook != IntPtr.Zero;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (IsRunning)
        {
            return;
        }

        const uint flags = NativeWindowInterop.WINEVENT_OUTOFCONTEXT | NativeWindowInterop.WINEVENT_SKIPOWNPROCESS;

        _foregroundHook = NativeWindowInterop.SetWinEventHook(
            NativeWindowInterop.EVENT_SYSTEM_FOREGROUND,
            NativeWindowInterop.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _winEventCallback,
            0,
            0,
            flags);

        _nameChangeHook = NativeWindowInterop.SetWinEventHook(
            NativeWindowInterop.EVENT_OBJECT_NAMECHANGE,
            NativeWindowInterop.EVENT_OBJECT_NAMECHANGE,
            IntPtr.Zero,
            _winEventCallback,
            0,
            0,
            flags);

        WindowContext? initial = GetCurrentActiveWindow();
        if (initial is not null)
        {
            EmitIfChanged(initial);
        }
    }

    public void Stop()
    {
        if (_foregroundHook != IntPtr.Zero)
        {
            _ = NativeWindowInterop.UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }

        if (_nameChangeHook != IntPtr.Zero)
        {
            _ = NativeWindowInterop.UnhookWinEvent(_nameChangeHook);
            _nameChangeHook = IntPtr.Zero;
        }
    }

    public WindowContext? GetCurrentActiveWindow()
    {
        IntPtr hwnd = NativeWindowInterop.GetForegroundWindow();
        return NativeWindowInterop.TryGetWindowContext(hwnd, _ownProcessId, out WindowContext? context)
            ? context
            : null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();
        _disposed = true;
    }

    internal static bool IsSameContext(WindowContext? previous, WindowContext current)
    {
        if (previous is null)
        {
            return false;
        }

        return previous.WindowHandle == current.WindowHandle
            && previous.ProcessId == current.ProcessId
            && string.Equals(previous.ProcessName, current.ProcessName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(previous.WindowTitle, current.WindowTitle, StringComparison.Ordinal);
    }

    private void OnWinEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (_disposed)
        {
            return;
        }

        if (eventType == NativeWindowInterop.EVENT_OBJECT_NAMECHANGE)
        {
            // Ignore child control name changes and background windows to keep idle CPU near 0%.
            if (idObject != NativeWindowInterop.OBJID_WINDOW || hwnd == IntPtr.Zero)
            {
                return;
            }

            if (hwnd != NativeWindowInterop.GetForegroundWindow())
            {
                return;
            }
        }

        IntPtr targetHwnd = hwnd != IntPtr.Zero ? hwnd : NativeWindowInterop.GetForegroundWindow();
        if (NativeWindowInterop.TryGetWindowContext(targetHwnd, _ownProcessId, out WindowContext? context) && context is not null)
        {
            EmitIfChanged(context);
        }
    }

    private void EmitIfChanged(WindowContext current)
    {
        if (IsSameContext(_lastContext, current))
        {
            return;
        }

        _lastContext = current;
        ActiveWindowChanged?.Invoke(this, current);
    }
}
