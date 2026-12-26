using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.App.Views;

/// <summary>
/// Transparent, always-on-top, click-through desktop pet overlay window that never steals focus.
/// </summary>
public partial class PetWindow : Window
{
    private readonly DispatcherTimer _reappearTimer;
    private bool _isPaused;
    private bool _hasExplicitPosition;

    public PetWindow()
    {
        InitializeComponent();
        Win32WindowStyles.ApplyNonActivatingOverlayStyles(this);

        _reappearTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromHours(1)
        };
        _reappearTimer.Tick += (_, _) =>
        {
            _reappearTimer.Stop();
            Show();
        };

        Loaded += (_, _) =>
        {
            if (!_hasExplicitPosition)
            {
                PositionAtBottomRightWorkArea();
            }
        };
    }

    public event EventHandler<bool>? PauseToggled;
    public event EventHandler<TeaseLevel>? TeaseLevelChanged;
    public event EventHandler? OpenSessionPopoverRequested;
    public event EventHandler? OpenPrivacyCenterRequested;
    public event EventHandler? OpenLogRequested;
    public event EventHandler? ExitRequested;
    public event EventHandler? PetClicked;
    public event EventHandler<(double Left, double Top)>? PositionChanged;

    public ContentControl SpeechBubbleHost => SpeechBubbleHostControl;
    public ContextMenu PetMenu => PetContextMenu;

    public void SetMood(PetMoodState mood)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => SetMood(mood));
            return;
        }

        IdleVisual.Visibility = mood == PetMoodState.Idle ? Visibility.Visible : Visibility.Collapsed;
        WorkingVisual.Visibility = mood == PetMoodState.Working ? Visibility.Visible : Visibility.Collapsed;
        PausedVisual.Visibility = mood == PetMoodState.Paused ? Visibility.Visible : Visibility.Collapsed;
        DistractedVisual.Visibility = mood == PetMoodState.Distracted ? Visibility.Visible : Visibility.Collapsed;
    }

    public void RestorePosition(double? savedLeft, double? savedTop)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => RestorePosition(savedLeft, savedTop));
            return;
        }

        if (savedLeft.HasValue && savedTop.HasValue &&
            double.IsFinite(savedLeft.Value) && double.IsFinite(savedTop.Value))
        {
            (double clampedLeft, double clampedTop) = ClampToWorkArea(savedLeft.Value, savedTop.Value);
            Left = clampedLeft;
            Top = clampedTop;
            _hasExplicitPosition = true;
        }
        else
        {
            PositionAtBottomRightWorkArea();
        }
    }

    public void SetPausedMenuState(bool isPaused)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => SetPausedMenuState(isPaused));
            return;
        }

        _isPaused = isPaused;
        PauseMenuItem.Header = isPaused ? "Tiếp tục theo dõi" : "Tạm dừng theo dõi";
    }

    public void SetSelectedTeaseLevel(TeaseLevel level)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => SetSelectedTeaseLevel(level));
            return;
        }

        GentleTeaseMenuItem.IsChecked = level == TeaseLevel.Gentle;
        FriendlyTeaseMenuItem.IsChecked = level == TeaseLevel.Friendly;
        SpicyTeaseMenuItem.IsChecked = level == TeaseLevel.Spicy;
    }

    public void HideFor(TimeSpan duration)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => HideFor(duration));
            return;
        }

        _reappearTimer.Stop();
        _reappearTimer.Interval = duration > TimeSpan.Zero ? duration : TimeSpan.FromMinutes(1);
        Hide();
        _reappearTimer.Start();
    }

    private void PositionAtBottomRightWorkArea()
    {
        Rect workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left, workArea.Right - Width - 8);
        Top = Math.Max(workArea.Top, workArea.Bottom - Height - 8);
    }

    private (double Left, double Top) ClampToWorkArea(double targetLeft, double targetTop)
    {
        Rect workArea = SystemParameters.WorkArea;
        double maxLeft = Math.Max(workArea.Left, workArea.Right - Width);
        double maxTop = Math.Max(workArea.Top, workArea.Bottom - Height);
        double clampedLeft = Math.Clamp(targetLeft, workArea.Left, maxLeft);
        double clampedTop = Math.Clamp(targetTop, workArea.Top, maxTop);
        return (clampedLeft, clampedTop);
    }

    private void PetBodyContainer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        double beforeLeft = Left;
        double beforeTop = Top;
        DragMove();

        double movedDistance = Math.Abs(Left - beforeLeft) + Math.Abs(Top - beforeTop);
        if (movedDistance < 3.0)
        {
            PetClicked?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            (double clampedLeft, double clampedTop) = ClampToWorkArea(Left, Top);
            Left = clampedLeft;
            Top = clampedTop;
            _hasExplicitPosition = true;
            PositionChanged?.Invoke(this, (Left, Top));
        }
    }

    private void PauseMenuItem_Click(object sender, RoutedEventArgs e)
    {
        bool nextPaused = !_isPaused;
        SetPausedMenuState(nextPaused);
        PauseToggled?.Invoke(this, nextPaused);
    }

    private void TeaseGentleMenuItem_Click(object sender, RoutedEventArgs e)
    {
        SetSelectedTeaseLevel(TeaseLevel.Gentle);
        TeaseLevelChanged?.Invoke(this, TeaseLevel.Gentle);
    }

    private void TeaseFriendlyMenuItem_Click(object sender, RoutedEventArgs e)
    {
        SetSelectedTeaseLevel(TeaseLevel.Friendly);
        TeaseLevelChanged?.Invoke(this, TeaseLevel.Friendly);
    }

    private void TeaseSpicyMenuItem_Click(object sender, RoutedEventArgs e)
    {
        SetSelectedTeaseLevel(TeaseLevel.Spicy);
        TeaseLevelChanged?.Invoke(this, TeaseLevel.Spicy);
    }

    private void HideOneHourMenuItem_Click(object sender, RoutedEventArgs e)
    {
        HideFor(TimeSpan.FromHours(1));
    }

    private void OpenSessionMenuItem_Click(object sender, RoutedEventArgs e)
    {
        OpenSessionPopoverRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OpenPrivacyCenterMenuItem_Click(object sender, RoutedEventArgs e)
    {
        OpenPrivacyCenterRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OpenLogMenuItem_Click(object sender, RoutedEventArgs e)
    {
        OpenLogRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        _reappearTimer.Stop();
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }
}
