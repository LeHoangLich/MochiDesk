using System.Windows;
using MochiDesk.App.Models;
using MochiDesk.App.Services;
using MochiDesk.App.Views;

namespace MochiDesk.App;

/// <summary>
/// Wires local storage, privacy blocklist, focus session engine, AI proxy client,
/// fullscreen guard, system tray, and desktop pet UI.
/// </summary>
public partial class App : Application
{
    private SettingsStore? _settingsStore;
    private UserSettings? _settings;
    private AiClassificationCache? _aiCache;
    private PrivacyBlocklist? _blocklist;
    private LocalContextClassifier? _classifier;
    private TransparencyLogService? _logService;
    private DialogueRepository? _dialogues;
    private AiProxyClient? _aiProxyClient;
    private FocusSessionService? _sessionService;
    private FocusTrackerService? _focusTracker;
    private ActiveWindowMonitor? _windowMonitor;
    private IFullscreenDetector? _fullscreenDetector;
    private StartupRegistrationService? _startupService;
    private TrayIconService? _trayIcon;
    private PetWindow? _petWindow;
    private SpeechBubbleControl? _speechBubble;
    private FocusSessionPopover? _sessionPopover;
    private PrivacyCenterWindow? _privacyCenterWindow;
    private LogWindow? _logWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _settingsStore = new SettingsStore();
        _settings = _settingsStore.Load();
        _aiCache = new AiClassificationCache();
        _blocklist = new PrivacyBlocklist();
        _blocklist.LoadCustomRules(_settings.CustomBlockedProcesses, _settings.CustomBlockedKeywords);

        _classifier = new LocalContextClassifier();
        _classifier.LoadPermanentWhitelist(_settings.PermanentWhitelistKeys);

        _logService = new TransparencyLogService(maxEntries: 200);
        _dialogues = new DialogueRepository { CurrentLevel = _settings.TeaseLevel };
        _aiProxyClient = new AiProxyClient(
            _aiCache,
            _logService,
            _settings.DeviceId,
            () => _settings.AiProxyEndpoint);

        _sessionService = new FocusSessionService();
        _fullscreenDetector = new FullscreenDetector();
        _startupService = new StartupRegistrationService();

        _focusTracker = new FocusTrackerService(
            _blocklist,
            _classifier,
            _logService,
            distractionThreshold: TimeSpan.FromSeconds(_settings.DistractionThresholdSeconds),
            sessionService: _sessionService,
            requireActiveSession: true,
            onPermanentWhitelistAdded: key =>
            {
                if (_settings is not null && _settingsStore is not null &&
                    !_settings.PermanentWhitelistKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    _settings.PermanentWhitelistKeys.Add(key);
                    _settingsStore.Save(_settings);
                }
            },
            aiResolver: _aiProxyClient);

        _windowMonitor = new ActiveWindowMonitor();

        if (e.Args.Contains("--smoke-exit", StringComparer.OrdinalIgnoreCase))
        {
            Shutdown(0);
            return;
        }

        _speechBubble = new SpeechBubbleControl();
        _petWindow = new PetWindow();
        _petWindow.SpeechBubbleHost.Content = _speechBubble;
        _petWindow.SetSelectedTeaseLevel(_settings.TeaseLevel);
        _petWindow.SetMood(PetMoodState.Idle);
        _petWindow.RestorePosition(_settings.PetWindowLeft, _settings.PetWindowTop);

        _trayIcon = new TrayIconService();
        _trayIcon.OpenSessionRequested += (_, _) => OpenSessionPopover();
        _trayIcon.ShowPetRequested += (_, _) => _petWindow.Show();
        _trayIcon.OpenPrivacyCenterRequested += (_, _) => OpenPrivacyCenterWindow();
        _trayIcon.OpenLogRequested += (_, _) => OpenTransparencyLogWindow();
        _trayIcon.ExitRequested += (_, _) => Shutdown(0);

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
            if (_fullscreenDetector.IsFullscreenAppActive())
            {
                return;
            }

            string line = _dialogues.GetNextDistractionLine();
            _speechBubble.ShowMessage(line, showWhitelistButton: true);
        };

        _sessionService.SessionCompleted += (_, snapshot) =>
        {
            if (_fullscreenDetector.IsFullscreenAppActive())
            {
                return;
            }

            _speechBubble.ShowMessage(
                $"Chúc mừng bạn đã hoàn thành phiên \"{snapshot.Goal}\"!",
                showWhitelistButton: false,
                autoHideAfter: TimeSpan.FromSeconds(6));
        };

        _speechBubble.WhitelistClicked += (_, _) =>
            _focusTracker.WhitelistCurrentWindow(permanent: true);

        _petWindow.PetClicked += (_, _) => OpenSessionPopover();
        _petWindow.PositionChanged += (_, pos) =>
        {
            _settings.PetWindowLeft = pos.Left;
            _settings.PetWindowTop = pos.Top;
            _settingsStore.Save(_settings);
        };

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
            _settings.TeaseLevel = level;
            _settingsStore.Save(_settings);
            _speechBubble.ShowMessage(
                $"Đã đổi giọng cà khịa sang: {DialogueRepository.GetDisplayName(level)}.",
                showWhitelistButton: false,
                autoHideAfter: TimeSpan.FromSeconds(3));
        };

        _petWindow.OpenSessionPopoverRequested += (_, _) => OpenSessionPopover();
        _petWindow.OpenPrivacyCenterRequested += (_, _) => OpenPrivacyCenterWindow();
        _petWindow.OpenLogRequested += (_, _) => OpenTransparencyLogWindow();
        _petWindow.ExitRequested += (_, _) => Shutdown(0);

        _petWindow.Show();
        _speechBubble.ShowMessage(
            "Mochi đang thư giãn! Bấm vào Mochi để bắt đầu Phiên tập trung nha.",
            showWhitelistButton: false,
            autoHideAfter: TimeSpan.FromSeconds(4));

        _windowMonitor.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        _windowMonitor?.Dispose();
        _focusTracker?.Dispose();
        _sessionService?.Dispose();
        _aiProxyClient?.Dispose();

        _sessionPopover?.Close();
        _privacyCenterWindow?.Close();
        _logWindow?.Close();
        _petWindow?.Close();

        base.OnExit(e);
    }

    private void OpenSessionPopover()
    {
        if (_sessionService is null)
        {
            return;
        }

        if (_sessionPopover is { IsLoaded: true })
        {
            _sessionPopover.Activate();
            return;
        }

        _sessionPopover = new FocusSessionPopover(_sessionService);
        _sessionPopover.Closed += (_, _) => _sessionPopover = null;
        _sessionPopover.Show();
    }

    private void OpenPrivacyCenterWindow()
    {
        if (_settings is null || _settingsStore is null || _blocklist is null || _classifier is null || _logService is null)
        {
            return;
        }

        if (_privacyCenterWindow is { IsLoaded: true })
        {
            if (_privacyCenterWindow.WindowState == WindowState.Minimized)
            {
                _privacyCenterWindow.WindowState = WindowState.Normal;
            }

            _privacyCenterWindow.Activate();
            return;
        }

        _privacyCenterWindow = new PrivacyCenterWindow(_settings, _settingsStore, _blocklist, _classifier, _logService);
        _privacyCenterWindow.SettingsSaved += (_, updated) =>
        {
            if (_dialogues is not null)
            {
                _dialogues.CurrentLevel = updated.TeaseLevel;
            }

            _petWindow?.SetSelectedTeaseLevel(updated.TeaseLevel);
            _focusTracker?.SetDistractionThreshold(TimeSpan.FromSeconds(updated.DistractionThresholdSeconds));
            _startupService?.SetEnabled(updated.StartWithWindows);
        };
        _privacyCenterWindow.Closed += (_, _) => _privacyCenterWindow = null;
        _privacyCenterWindow.Show();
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
