using System.Windows;
using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.App.Views;

/// <summary>
/// Compact popover window to start, pause/resume, or end a Focus Session.
/// </summary>
public partial class FocusSessionPopover : Window
{
    private readonly FocusSessionService _sessionService;

    public FocusSessionPopover(FocusSessionService sessionService)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        InitializeComponent();

        ApplySnapshot(_sessionService.GetSnapshot());
        _sessionService.SessionChanged += OnSessionChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        _sessionService.SessionChanged -= OnSessionChanged;
        base.OnClosed(e);
    }

    private void OnSessionChanged(object? sender, FocusSessionSnapshot snapshot)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => OnSessionChanged(sender, snapshot));
            return;
        }

        ApplySnapshot(snapshot);
    }

    private void ApplySnapshot(FocusSessionSnapshot snapshot)
    {
        bool isActive = snapshot.State is FocusSessionState.Running or FocusSessionState.Paused;
        SetupPanel.Visibility = isActive ? Visibility.Collapsed : Visibility.Visible;
        ActivePanel.Visibility = isActive ? Visibility.Visible : Visibility.Collapsed;

        if (!isActive)
        {
            return;
        }

        ActiveGoalText.Text = snapshot.Goal;
        int totalMinutes = (int)Math.Floor(snapshot.Remaining.TotalMinutes);
        CountdownText.Text = $"{totalMinutes:D2}:{snapshot.Remaining.Seconds:D2}";

        if (snapshot.State == FocusSessionState.Paused)
        {
            ActiveStatusText.Text = "Phiên đang tạm dừng";
            ActiveStatusText.Foreground = System.Windows.Media.Brushes.SlateGray;
            PauseResumeButton.Content = "Tiếp tục";
        }
        else
        {
            ActiveStatusText.Text = "Đang tập trung";
            ActiveStatusText.Foreground = System.Windows.Media.Brushes.ForestGreen;
            PauseResumeButton.Content = "Tạm dừng";
        }
    }

    private void DurationPreset_Checked(object sender, RoutedEventArgs e)
    {
        if (CustomMinutesTextBox is not null && DurationCustomRadio is not null)
        {
            CustomMinutesTextBox.IsEnabled = DurationCustomRadio.IsChecked == true;
        }
    }

    private void StartSessionButton_Click(object sender, RoutedEventArgs e)
    {
        int minutes = 25;
        if (Duration45Radio.IsChecked == true)
        {
            minutes = 45;
        }
        else if (Duration60Radio.IsChecked == true)
        {
            minutes = 60;
        }
        else if (DurationCustomRadio.IsChecked == true)
        {
            if (!int.TryParse(CustomMinutesTextBox.Text.Trim(), out minutes) || minutes < 1 || minutes > 240)
            {
                MessageBox.Show("Vui lòng nhập số phút từ 1 đến 240.", "MochiDesk", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
        }

        _sessionService.StartSession(GoalTextBox.Text, TimeSpan.FromMinutes(minutes));
    }

    private void PauseResumeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_sessionService.State == FocusSessionState.Paused)
        {
            _sessionService.ResumeSession();
        }
        else
        {
            _sessionService.PauseSession();
        }
    }

    private void EndSessionButton_Click(object sender, RoutedEventArgs e)
    {
        _sessionService.EndSession();
    }
}
