using System.Windows;
using MochiDesk.App.Models;
using MochiDesk.App.Services;
using MochiDesk.App.Views;

namespace MochiDesk.App;

/// <summary>
/// Wires the local-first context engine, privacy blocklist, transparency log, and pet UI.
/// </summary>
public partial class App : Application
{
    private PrivacyBlocklist? _blocklist;
    private LocalContextClassifier? _classifier;
    private TransparencyLogService? _logService;
    private DialogueRepository? _dialogues;
    private FocusTrackerService? _focusTracker;
    private ActiveWindowMonitor? _windowMonitor;
    private PetWindow? _petWindow;
    private SpeechBubbleControl? _speechBubble;
    private LogWindow? _logWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _blocklist = new PrivacyBlocklist();
        _classifier = new LocalContextClassifier();
        _logService = new TransparencyLogService(maxEntries: 200);
        _dialogues = new DialogueRepository();
        _focusTracker = new FocusTrackerService(
            _blocklist,
            _classifier,
            _logService,
            distractionThreshold: TimeSpan.FromSeconds(10));
        _windowMonitor = new ActiveWindowMonitor();

        if (e.Args.Contains("--smoke-exit", StringComparer.OrdinalIgnoreCase))
        {
            Shutdown(0);
            return;
        }

        _speechBubble = new SpeechBubbleControl();
        _petWindow = new PetWindow();
        _petWindow.SpeechBubbleHost.Content = _speechBubble;
        _petWindow.SetSelectedTeaseLevel(_dialogues.CurrentLevel);

        _windowMonitor.ActiveWindowChanged += (_, context) =>
            _focusTracker.ProcessWindowContext(context);

        _focusTracker.MoodChanged += (_, mood) =>
        {
            _petWindow.SetMood(mood);
            if (mood != PetMoodState.Distracted)
            {
                _speechBubble.HideBubble();
            }
        };

        _focusTracker.DistractionThresholdReached += (_, _) =>
        {
            string line = _dialogues.GetNextDistractionLine();
            _speechBubble.ShowMessage(line, showWhitelistButton: true);
        };

        _speechBubble.WhitelistClicked += (_, _) =>
            _focusTracker.WhitelistCurrentWindow();

        _petWindow.PauseToggled += (_, isPaused) =>
        {
            _focusTracker.SetPaused(isPaused);
            if (isPaused)
            {
                _speechBubble.HideBubble();
            }
        };

        _petWindow.TeaseLevelChanged += (_, level) =>
        {
            _dialogues.CurrentLevel = level;
            _speechBubble.ShowMessage(
                $"Đã đổi giọng cà khịa sang: {DialogueRepository.GetDisplayName(level)}.",
                showWhitelistButton: false,
                autoHideAfter: TimeSpan.FromSeconds(3));
        };

        _petWindow.OpenLogRequested += (_, _) => OpenTransparencyLogWindow();
        _petWindow.ExitRequested += (_, _) => Shutdown(0);

        _petWindow.Show();
        _speechBubble.ShowMessage(
            "Mochi đã lên góc màn hình cùng bạn làm việc nè!",
            showWhitelistButton: false,
            autoHideAfter: TimeSpan.FromSeconds(4));

        _windowMonitor.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _windowMonitor?.Dispose();
        _focusTracker?.Dispose();

        if (_logWindow is not null)
        {
            _logWindow.Close();
            _logWindow = null;
        }

        if (_petWindow is not null)
        {
            _petWindow.Close();
            _petWindow = null;
        }

        base.OnExit(e);
    }

    private void OpenTransparencyLogWindow()
    {
        if (_logService is null)
        {
            return;
        }

        if (_logWindow is { IsLoaded: true })
        {
            if (_logWindow.WindowState == WindowState.Minimized)
            {
                _logWindow.WindowState = WindowState.Normal;
            }

            _logWindow.Activate();
            return;
        }

        _logWindow = new LogWindow(_logService);
        _logWindow.Closed += (_, _) => _logWindow = null;
        _logWindow.Show();
    }
}
