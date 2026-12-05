using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using SkyBadge.Infrastructure;
using SkyBadge.Models;
using SkyBadge.Services;

namespace SkyBadge.ViewModels;

public sealed class LogPageViewModel : ObservableObject
{
    private readonly Logger _logger;
    private bool _autoScroll = true;

    public LogPageViewModel()
    {
        _logger = AppServices.Logger;
        _logger.EntryAdded += OnEntryAdded;
        foreach (var entry in _logger.Snapshot()) Entries.Add(entry);
        ClearCommand = new RelayCommand(() => Entries.Clear());
        CopyCommand = new RelayCommand(Copy);
        ImportCommand = new AsyncRelayCommand(ImportHookLogAsync);
    }

    public ObservableCollection<LogEntry> Entries { get; } = new();

    public ICommand ClearCommand { get; }
    public ICommand CopyCommand { get; }
    public ICommand ImportCommand { get; }

    public bool AutoScroll
    {
        get => _autoScroll;
        set => SetProperty(ref _autoScroll, value);
    }

    public event EventHandler? ScrollRequested;

    private void OnEntryAdded(object? sender, LogEntry entry)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            Entries.Add(entry);
            if (Entries.Count > 2600)
            {
                for (var i = 0; i < 700 && Entries.Count > 0; i++) Entries.RemoveAt(0);
            }
            if (AutoScroll) ScrollRequested?.Invoke(this, EventArgs.Empty);
        });
    }

    private void Copy()
    {
        if (Entries.Count == 0) return;
        Clipboard.SetText(string.Join(Environment.NewLine,
            Entries.Select(e => $"[{e.TimeText}] {e.Text}")));
        _logger.Log("日志已复制到剪贴板", LogKind.Dim);
    }

    private async Task ImportHookLogAsync()
    {
        var lines = await Task.Run(() => AppServices.Injection.ReadHookLog(300));
        if (lines.Count == 0)
        {
            _logger.Log("没找到 hook.log（Hook 还没启动过）", LogKind.Warning);
            return;
        }
        _logger.Log($"===== hook.log 最近 {lines.Count} 行 =====", LogKind.Dim);
        foreach (var line in lines) _logger.Log(line, LogKind.Dim);
        await Task.CompletedTask;
    }
}
