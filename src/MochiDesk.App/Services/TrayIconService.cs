using System.Runtime.InteropServices;

namespace MochiDesk.App.Services;

/// <summary>
/// Manages the Windows System Tray icon and quick menu for MochiDesk.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;
    private readonly System.Drawing.Icon _trayIcon;
    private bool _disposed;

    public TrayIconService()
    {
        _trayIcon = CreateMochiIcon();

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Mở Phiên tập trung", null, (_, _) => OpenSessionRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Hiện Mochi", null, (_, _) => ShowPetRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Trung tâm Quyền riêng tư & Cài đặt", null, (_, _) => OpenPrivacyCenterRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Xem Nhật ký minh bạch", null, (_, _) => OpenLogRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Thoát MochiDesk", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = _trayIcon,
            Text = "MochiDesk — Đồng hành tập trung",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => ShowPetRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? OpenSessionRequested;
    public event EventHandler? ShowPetRequested;
    public event EventHandler? OpenPrivacyCenterRequested;
    public event EventHandler? OpenLogRequested;
    public event EventHandler? ExitRequested;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _trayIcon.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);

    private static System.Drawing.Icon CreateMochiIcon()
    {
        using var bitmap = new System.Drawing.Bitmap(16, 16);
        using (var g = System.Drawing.Graphics.FromImage(bitmap))
        {
            g.Clear(System.Drawing.Color.Transparent);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            using var bodyBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 246, 232));
            using var borderPen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(75, 59, 43), 1.5f);
            using var eyeBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(45, 36, 30));

            g.FillEllipse(bodyBrush, 2, 3, 12, 11);
            g.DrawEllipse(borderPen, 2, 3, 12, 11);
            g.FillEllipse(eyeBrush, 5, 7, 2, 2);
            g.FillEllipse(eyeBrush, 9, 7, 2, 2);
        }

        IntPtr hIcon = bitmap.GetHicon();
        try
        {
            using var tempIcon = System.Drawing.Icon.FromHandle(hIcon);
            return (System.Drawing.Icon)tempIcon.Clone();
        }
        finally
        {
            _ = DestroyIcon(hIcon);
        }
    }
}
