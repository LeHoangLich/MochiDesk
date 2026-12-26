using System.Collections.ObjectModel;
using System.Windows;
using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.App.Views;

/// <summary>
/// Transparency log window displaying evaluated windows and redacted blocklist events in real time.
/// </summary>
public partial class LogWindow : Window
{
    private readonly TransparencyLogService _logService;
    private readonly ObservableCollection<LogRow> _rows = [];

    public LogWindow(TransparencyLogService logService)
    {
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));
        InitializeComponent();

        LogDataGrid.ItemsSource = _rows;
        LoadExistingEntries();
        _logService.EntryAdded += OnEntryAdded;
    }

    public int DisplayedRowCount => _rows.Count;

    protected override void OnClosed(EventArgs e)
    {
        _logService.EntryAdded -= OnEntryAdded;
        base.OnClosed(e);
    }

    private void LoadExistingEntries()
    {
        _rows.Clear();
        bool aiOnly = AiOnlyCheckBox.IsChecked == true;
        IEnumerable<TransparencyLogEntry> source = aiOnly
            ? _logService.GetAiSentEntries()
            : _logService.GetEntries();

        foreach (TransparencyLogEntry entry in source)
        {
            _rows.Add(LogRow.FromEntry(entry));
        }
    }

    private void OnEntryAdded(object? sender, TransparencyLogEntry entry)
    {
        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(() => OnEntryAdded(sender, entry));
            return;
        }

        if (AiOnlyCheckBox.IsChecked == true && entry.Action != TransparencyLogAction.AiSent)
        {
            return;
        }

        _rows.Insert(0, LogRow.FromEntry(entry));
    }

    private void AiOnlyCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        LoadExistingEntries();
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        _logService.Clear();
        _rows.Clear();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    internal sealed record LogRow(string TimeText, string CategoryText, string SummaryText)
    {
        public static LogRow FromEntry(TransparencyLogEntry entry) =>
            new(
                entry.Timestamp.ToLocalTime().ToString("HH:mm:ss"),
                entry.CategoryLabel ?? entry.Action.ToString(),
                entry.Summary);
    }
}
