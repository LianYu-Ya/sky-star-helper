using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using SkyBadge.Infrastructure;
using SkyBadge.Models;
using SkyBadge.Services;
using Wpf.Ui.Controls;

namespace SkyBadge.ViewModels;

public sealed class StatusPageViewModel : ObservableObject
{
    private readonly StatusService _status;
    private readonly InjectionCoordinator _coordinator;
    private bool _isBusy;
    private bool _gameDetected;

    public StatusPageViewModel()
    {
        _status = AppServices.Status;
        _coordinator = AppServices.Coordinator;
        RefreshCommand = new AsyncRelayCommand(() => _status.RefreshAsync(), () => !IsBusy);
        InjectModuleCommand = new AsyncRelayCommand(
            _coordinator.InjectModuleAsync, () => !IsBusy && (_gameDetected || AppServices.Debug.Enabled));
        DiagnoseCommand = new AsyncRelayCommand(_coordinator.DiagnoseAsync, () => !IsBusy);
        _status.Changed += OnStatusChanged;
        AppServices.Debug.Changed += (_, _) =>
            Application.Current?.Dispatcher.BeginInvoke(() =>
                (InjectModuleCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged());
        _coordinator.BusyChanged += OnBusyChanged;
        UpdateRows(_status.Current);
    }

    public ObservableCollection<StatusRow> Rows { get; } = new();

    public ICommand RefreshCommand { get; }
    public ICommand InjectModuleCommand { get; }
    public ICommand DiagnoseCommand { get; }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value)) return;
            (RefreshCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            (InjectModuleCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            (DiagnoseCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    private void OnStatusChanged(object? sender, BadgeStatus status)
    {
        Application.Current?.Dispatcher.BeginInvoke(() => UpdateRows(status));
    }

    private void OnBusyChanged(object? sender, bool busy)
    {
        Application.Current?.Dispatcher.BeginInvoke(() => IsBusy = busy);
    }

    private void UpdateRows(BadgeStatus status)
    {
        var detected = status.Pid > 0;
        if (_gameDetected != detected)
        {
            _gameDetected = detected;
            (InjectModuleCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        }

        Rows.Clear();

        var gameText = status.Pid switch
        {
            > 0 => $"Sky.exe · PID {status.Pid}",
            0 => "未运行",
            _ => "无法枚举",
        };
        Rows.Add(new StatusRow(SymbolRegular.XboxController24, "游戏进程", gameText,
            status.Pid > 0 ? StatusTone.Ok : StatusTone.Error));

        Rows.Add(new StatusRow(SymbolRegular.PlugConnected24, "注入模块",
            status.ModuleLoaded ? "已加载" : status.Pid > 0 ? "未加载" : "—",
            status.ModuleLoaded ? StatusTone.Ok : status.Pid > 0 ? StatusTone.Warn : StatusTone.Muted));

        Rows.Add(new StatusRow(SymbolRegular.Pulse24, "Hook 通道",
            status.Connected ? "已连接" : status.Pid > 0 ? "未连接" : "—",
            status.Connected ? StatusTone.Ok : status.Pid > 0 ? StatusTone.Warn : StatusTone.Muted));

        Rows.Add(new StatusRow(SymbolRegular.ShieldCheckmark24, "当前权限",
            status.Admin ? "管理员" : "普通用户",
            status.Admin ? StatusTone.Ok : StatusTone.Warn));

        Rows.Add(new StatusRow(SymbolRegular.ArrowSync24, "Hook ticks",
            status.Ticks?.ToString() ?? "—",
            status.Ticks is null ? StatusTone.Muted : StatusTone.Ok));
    }
}
