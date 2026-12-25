using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Services.Logging;

namespace Synesthesia_Audio.ViewModels;

public partial class LogViewerViewModel : BaseViewModel
{
    private readonly LogService _logService;
    private readonly IDialogService _dialog;
    private bool _showingAll;
    private List<string> _allLines = new();

    public bool ShowTailOnly => !_showingAll;

    public ObservableCollection<string> LogLines { get; } = new();

    [ObservableProperty]
    private string _modeLabel = "Last 500 lines (tap for all)";

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _selectedLevel = "All";

    public static readonly string[] LevelOptions = { "All", "Error", "Warning", "Info" };

    public LogViewerViewModel(LogService logService, IDialogService dialogService)
    {
        _logService = logService;
        _dialog = dialogService;
        Title = "Application Logs";
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();
    partial void OnSelectedLevelChanged(string value) => ApplyFilter();

    private void SetLogContent(string content)
    {
        var text = content ?? string.Empty;
        _allLines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        IEnumerable<string> filtered = _allLines;

        if (!string.Equals(SelectedLevel, "All", StringComparison.OrdinalIgnoreCase))
        {
            var marker = SelectedLevel switch
            {
                "Error" => "[ERR",
                "Warning" => "[WRN",
                "Info" => "[INF",
                _ => string.Empty
            };
            if (marker.Length > 0)
            {
                filtered = filtered.Where(l =>
                    l.Contains(marker, StringComparison.OrdinalIgnoreCase) ||
                    l.Contains(SelectedLevel, StringComparison.OrdinalIgnoreCase));
            }
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var q = SearchText.Trim();
            filtered = filtered.Where(l => l.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        var result = filtered.ToList();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            LogLines.Clear();
            foreach (var line in result)
                LogLines.Add(line);
        });
    }

    public async Task LoadTailAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var content = await _logService.ReadTailAsync(500);
            _showingAll = false;
            OnPropertyChanged(nameof(ShowTailOnly));
            ModeLabel = "Last 500 lines (tap for all)";
            SetLogContent(content);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ToggleModeAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            if (_showingAll)
            {
                var content = await _logService.ReadTailAsync(500);
                _showingAll = false;
                OnPropertyChanged(nameof(ShowTailOnly));
                ModeLabel = "Last 500 lines (tap for all)";
                SetLogContent(content);
            }
            else
            {
                var content = await _logService.ReadAllLogsAsync();
                _showingAll = true;
                OnPropertyChanged(nameof(ShowTailOnly));
                ModeLabel = "Showing all logs (tap for recent)";
                SetLogContent(content);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var content = _showingAll
                ? await _logService.ReadAllLogsAsync()
                : await _logService.ReadTailAsync(500);
            SetLogContent(content);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CopyAsync()
    {
        try
        {
            var content = string.Join(Environment.NewLine, LogLines);
            await Clipboard.Default.SetTextAsync(content);
            await _dialog.AlertAsync("Copied", "Visible log lines copied to clipboard.", "OK");
        }
        catch (Exception ex)
        {
            await _dialog.AlertAsync("Copy Failed", $"Could not copy logs to clipboard: {ex.Message}", "OK");
        }
    }

    [RelayCommand]
    private async Task OpenFileAsync()
    {
        try
        {
            if (!File.Exists(_logService.GetLogFilePath()))
            {
                await _dialog.AlertAsync("No Log File", "No log file has been recorded yet.", "OK");
                return;
            }
            await _logService.OpenLogFileAsync();
        }
        catch (Exception ex)
        {
            await _dialog.AlertAsync("Open Failed", $"Could not open log file: {ex.Message}", "OK");
        }
    }
}
