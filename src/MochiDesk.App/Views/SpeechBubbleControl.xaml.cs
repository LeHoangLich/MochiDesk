using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MochiDesk.App.Views;

/// <summary>
/// Non-focus-stealing Vietnamese speech bubble with auto-hide and a one-tap whitelist button.
/// </summary>
public partial class SpeechBubbleControl : UserControl
{
    private readonly DispatcherTimer _autoHideTimer;

    public SpeechBubbleControl()
    {
        InitializeComponent();

        _autoHideTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(7)
        };
        _autoHideTimer.Tick += (_, _) => HideBubble();
    }

    public event EventHandler? WhitelistClicked;

    public void ShowMessage(string message, bool showWhitelistButton = true, TimeSpan? autoHideAfter = null)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => ShowMessage(message, showWhitelistButton, autoHideAfter));
            return;
        }

        _autoHideTimer.Stop();
        MessageTextBlock.Text = message;
        WhitelistButton.Visibility = showWhitelistButton ? Visibility.Visible : Visibility.Collapsed;
        Visibility = Visibility.Visible;

        _autoHideTimer.Interval = autoHideAfter is { TotalMilliseconds: > 0 }
            ? autoHideAfter.Value
            : TimeSpan.FromSeconds(7);
        _autoHideTimer.Start();
    }

    public void HideBubble()
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(HideBubble);
            return;
        }

        _autoHideTimer.Stop();
        Visibility = Visibility.Collapsed;
    }

    private void WhitelistButton_Click(object sender, RoutedEventArgs e)
    {
        HideBubble();
        WhitelistClicked?.Invoke(this, EventArgs.Empty);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        HideBubble();
    }
}
