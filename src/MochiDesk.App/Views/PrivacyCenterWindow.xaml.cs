using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.App.Views;

/// <summary>
/// Privacy Center and Settings window covering general settings, custom blocklist,
/// permanent whitelist, and the live "What was sent to AI" transparency log.
/// </summary>
public partial class PrivacyCenterWindow : Window
{
    private readonly UserSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly PrivacyBlocklist _blocklist;
    private readonly LocalContextClassifier _classifier;
    private readonly TransparencyLogService _logService;
    private readonly ObservableCollection<LogWindow.LogRow> _aiSentRows = [];

    public PrivacyCenterWindow(
        UserSettings settings,
        SettingsStore settingsStore,
        PrivacyBlocklist blocklist,
        LocalContextClassifier classifier,
        TransparencyLogService logService)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _blocklist = blocklist ?? throw new ArgumentNullException(nameof(blocklist));
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));

        InitializeComponent();

        AiSentDataGrid.ItemsSource = _aiSentRows;
        LoadAllTabs();
        _logService.EntryAdded += OnLogEntryAdded;
    }

    public event EventHandler<UserSettings>? SettingsSaved;

    protected override void OnClosed(EventArgs e)
    {
        _logService.EntryAdded -= OnLogEntryAdded;
        base.OnClosed(e);
    }

    private void LoadAllTabs()
    {
        SelectComboByTag(TeaseLevelCombo, _settings.TeaseLevel.ToString());
        SelectComboByTag(ThresholdCombo, _settings.DistractionThresholdSeconds.ToString());
        StartWithWindowsCheckBox.IsChecked = _settings.StartWithWindows;
        ProxyEndpointTextBox.Text = _settings.AiProxyEndpoint ?? string.Empty;

        RefreshCustomLists();

        _aiSentRows.Clear();
        foreach (TransparencyLogEntry entry in _logService.GetAiSentEntries())
        {
            _aiSentRows.Add(LogWindow.LogRow.FromEntry(entry));
        }
    }

    private void RefreshCustomLists()
    {
        BlockedProcessesListBox.ItemsSource = _settings.CustomBlockedProcesses.ToList();
        BlockedKeywordsListBox.ItemsSource = _settings.CustomBlockedKeywords.ToList();
        WhitelistListBox.ItemsSource = _settings.PermanentWhitelistKeys.ToList();
    }

    private void OnLogEntryAdded(object? sender, TransparencyLogEntry entry)
    {
        if (entry.Action != TransparencyLogAction.AiSent)
        {
            return;
        }

        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => OnLogEntryAdded(sender, entry));
            return;
        }

        _aiSentRows.Insert(0, LogWindow.LogRow.FromEntry(entry));
    }

    private void SaveGeneralButton_Click(object sender, RoutedEventArgs e)
    {
        if (TeaseLevelCombo.SelectedItem is ComboBoxItem teaseItem &&
            Enum.TryParse<TeaseLevel>(teaseItem.Tag?.ToString(), out TeaseLevel parsedTease))
        {
            _settings.TeaseLevel = parsedTease;
        }

        if (ThresholdCombo.SelectedItem is ComboBoxItem thresholdItem &&
            int.TryParse(thresholdItem.Tag?.ToString(), out int seconds))
        {
            _settings.DistractionThresholdSeconds = seconds;
        }

        _settings.StartWithWindows = StartWithWindowsCheckBox.IsChecked == true;
        string endpoint = ProxyEndpointTextBox.Text.Trim();
        _settings.AiProxyEndpoint = string.IsNullOrWhiteSpace(endpoint) ? null : endpoint;

        _settingsStore.Save(_settings);
        SettingsSaved?.Invoke(this, _settings);
        MessageBox.Show("Đã lưu cài đặt.", "MochiDesk", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void AddBlockedProcessButton_Click(object sender, RoutedEventArgs e)
    {
        string value = BlockedProcessInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (!_settings.CustomBlockedProcesses.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            _settings.CustomBlockedProcesses.Add(value);
            _blocklist.AddBlockedProcess(value);
            _settingsStore.Save(_settings);
            RefreshCustomLists();
        }

        BlockedProcessInput.Clear();
    }

    private void RemoveBlockedProcessButton_Click(object sender, RoutedEventArgs e)
    {
        if (BlockedProcessesListBox.SelectedItem is not string selected)
        {
            return;
        }

        _settings.CustomBlockedProcesses.Remove(selected);
        _blocklist.RemoveCustomProcess(selected);
        _settingsStore.Save(_settings);
        RefreshCustomLists();
    }

    private void AddBlockedKeywordButton_Click(object sender, RoutedEventArgs e)
    {
        string value = BlockedKeywordInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (!_settings.CustomBlockedKeywords.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            _settings.CustomBlockedKeywords.Add(value);
            _blocklist.AddBlockedKeyword(value);
            _settingsStore.Save(_settings);
            RefreshCustomLists();
        }

        BlockedKeywordInput.Clear();
    }

    private void RemoveBlockedKeywordButton_Click(object sender, RoutedEventArgs e)
    {
        if (BlockedKeywordsListBox.SelectedItem is not string selected)
        {
            return;
        }

        _settings.CustomBlockedKeywords.Remove(selected);
        _blocklist.RemoveCustomKeyword(selected);
        _settingsStore.Save(_settings);
        RefreshCustomLists();
    }

    private void RemoveWhitelistButton_Click(object sender, RoutedEventArgs e)
    {
        if (WhitelistListBox.SelectedItem is not string selected)
        {
            return;
        }

        _settings.PermanentWhitelistKeys.Remove(selected);
        _classifier.RemovePermanentWhitelistKey(selected);
        _settingsStore.Save(_settings);
        RefreshCustomLists();
    }

    private static void SelectComboByTag(ComboBox comboBox, string tag)
    {
        foreach (object item in comboBox.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                comboBox.SelectedItem = cbi;
                return;
            }
        }

        if (comboBox.Items.Count > 0)
        {
            comboBox.SelectedIndex = 0;
        }
    }
}
