using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using SkyBadge.Infrastructure;
using SkyBadge.Models;
using SkyBadge.Services;

namespace SkyBadge.ViewModels;

public sealed class SettingsPageViewModel : ObservableObject
{
    private readonly Logger _logger;
    private string _themeChoice = "Light";
    private bool _isAdmin;

    public SettingsPageViewModel()
    {
        _logger = AppServices.Logger;
        AppServices.Theme.Changed += OnThemeChanged;
        AppServices.Theme.CloseBehaviorChanged += (_, _) =>
            Application.Current?.Dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(CloseChoice)));
        AppServices.Status.Changed += OnStatusChanged;
        AppPaths.DataDirectoryChanged += OnDataDirectoryChanged;

        _themeChoice = AppServices.Theme.Preference;
        _isAdmin = AppServices.Injector.IsAdmin;

        CopyPathCommand = new RelayCommand<string>(CopyPath);
        OpenPathCommand = new RelayCommand<string>(OpenPath);
        RestartAdminCommand = new RelayCommand(RestartAsAdmin);
        OpenGitHubCommand = new RelayCommand(OpenGitHub);
        ChangeDataDirCommand = new RelayCommand(ChangeDataDir);
        ResetDataDirCommand = new RelayCommand(ResetDataDir);
        OpenDataDirCommand = new RelayCommand(() => OpenPath("data"));
        ToggleDebugCommand = new RelayCommand(ToggleDebug);
        WheelStore.EnsureLoaded();
        WheelStore.Changed += () => Application.Current?.Dispatcher.BeginInvoke(() =>
            OnPropertyChanged(nameof(WheelHotkeyText)));
        SetThemeCommand = new RelayCommand<string>(SetTheme);
        SetCloseBehaviorCommand = new RelayCommand<string>(mode =>
            AppServices.Theme.SetCloseToTray(string.Equals(mode, "Tray", StringComparison.OrdinalIgnoreCase)));

        BuildPaths();
    }

    public ObservableCollection<PathItem> Paths { get; } = new();

    public string AppDir => AppPaths.AppDir;
    public string UserDataDir => AppPaths.UserDataDir;
    public string HookDataDir => AppPaths.DataDir;
    public string DllPath => AppPaths.DllPath;
    public string BadgesPath => AppPaths.BadgesPath;
    public string ConfigPath => AppPaths.ConfigPath;
    public string AppearancePath => AppPaths.AppearancePath;
    public bool HasCustomDataDir => AppPaths.HasCustomDataDir;
    public string DataDirStatus => HasCustomDataDir ? "自定义数据目录" : "默认目录";

    public string ThemeChoice
    {
        get => _themeChoice;
        private set => SetProperty(ref _themeChoice, value);
    }

    public ICommand SetThemeCommand { get; }
    public ICommand SetCloseBehaviorCommand { get; }

    public string CloseChoice => AppServices.Theme.CloseToTray ? "Tray" : "Exit";

    public bool IsAdmin
    {
        get => _isAdmin;
        private set
        {
            if (!SetProperty(ref _isAdmin, value)) return;
            OnPropertyChanged(nameof(AdminText));
        }
    }

    public string AdminText => IsAdmin ? "当前以管理员身份运行" : "当前为普通用户权限";

    public ICommand CopyPathCommand { get; }
    public ICommand OpenPathCommand { get; }
    public ICommand RestartAdminCommand { get; }
    public ICommand OpenGitHubCommand { get; }
    public ICommand ChangeDataDirCommand { get; }
    public ICommand ResetDataDirCommand { get; }
    public ICommand OpenDataDirCommand { get; }
    public ICommand ToggleDebugCommand { get; }

    public bool DebugEnabled => AppServices.Debug.Enabled;

    public string DebugButtonText => DebugEnabled ? "关闭调试模式" : "开启调试模式";

    private string _wheelHotkeyHint = string.Empty;

    public string WheelHotkeyText => string.IsNullOrWhiteSpace(WheelStore.Hotkey) ? "未设置" : WheelStore.Hotkey;

    public string WheelHotkeyHint
    {
        get => _wheelHotkeyHint;
        private set => SetProperty(ref _wheelHotkeyHint, value);
    }

    public void ApplyWheelHotkey(string text)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            WheelStore.SetHotkey(string.Empty);
            AppServices.Hotkeys.Release(WheelStore.HotkeyId);
            WheelHotkeyHint = string.Empty;
            OnPropertyChanged(nameof(WheelHotkeyText));
            return;
        }

        var other = BadgePageViewModel.Shared.Items.FirstOrDefault(item => HotkeyGesture.Same(item.Hotkey, text));
        if (other is not null)
        {
            WheelHotkeyHint = $"和「{other.Name}」的快捷键冲突。";
            return;
        }

        if (!AppServices.Hotkeys.TryBind(WheelStore.HotkeyId, text, out var error))
        {
            WheelHotkeyHint = error ?? "快捷键无法注册。";
            return;
        }

        WheelStore.SetHotkey(text);
        WheelHotkeyHint = string.Empty;
        OnPropertyChanged(nameof(WheelHotkeyText));
    }

    public event EventHandler? DebugConfirmRequested;

    private void SetTheme(string? theme)
    {
        if (string.IsNullOrWhiteSpace(theme)) return;
        AppServices.Theme.Apply(theme);
    }

    private void ToggleDebug()
    {
        if (AppServices.Debug.Enabled)
        {
            AppServices.Debug.SetEnabled(false);
            RaiseDebug();
            _logger.Log("调试模式已关闭", LogKind.Dim);
            return;
        }

        DebugConfirmRequested?.Invoke(this, EventArgs.Empty);
    }

    public void EnableDebug()
    {
        AppServices.Debug.SetEnabled(true);
        RaiseDebug();
        _logger.Log("调试模式已开启，本次运行内不检查游戏和注入", LogKind.Warning);
    }

    private void RaiseDebug()
    {
        OnPropertyChanged(nameof(DebugEnabled));
        OnPropertyChanged(nameof(DebugButtonText));
    }

    private void BuildPaths()
    {
        Paths.Clear();
        Paths.Add(new PathItem("app", "程序目录", AppDir, true));
        Paths.Add(new PathItem("hook", "Hook 运行目录", HookDataDir, true));
        Paths.Add(new PathItem("dll", "注入模块", DllPath, false));
        Paths.Add(new PathItem("badges", "徽章文件", BadgesPath, false));
        Paths.Add(new PathItem("config", "配置文件", ConfigPath, false));
        Paths.Add(new PathItem("appearance", "外观配置", AppearancePath, false));
    }

    private void OnDataDirectoryChanged(object? sender, EventArgs e)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            BuildPaths();
            OnPropertyChanged(nameof(UserDataDir));
            OnPropertyChanged(nameof(BadgesPath));
            OnPropertyChanged(nameof(ConfigPath));
            OnPropertyChanged(nameof(HasCustomDataDir));
            OnPropertyChanged(nameof(DataDirStatus));
        });
    }

    private void OnThemeChanged(object? sender, string theme)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            ThemeChoice = theme;
        });
    }

    private void OnStatusChanged(object? sender, BadgeStatus status)
    {
        Application.Current?.Dispatcher.BeginInvoke(() => IsAdmin = status.Admin);
    }

    private string? PathFor(string key) => key switch
    {
        "app" => AppDir,
        "data" => UserDataDir,
        "hook" => HookDataDir,
        "dll" => DllPath,
        "badges" => BadgesPath,
        "config" => ConfigPath,
        "appearance" => AppearancePath,
        "readme" => AppPaths.ReadmePath,
        _ => null,
    };

    private const string GitHubRepositoryUrl = "https://github.com/LianYu-Ya/sky-star-helper";

    private void OpenGitHub()
    {
        try
        {
            Process.Start(new ProcessStartInfo(GitHubRepositoryUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _logger.Log("打开 GitHub 失败：" + ex.Message, LogKind.Error);
        }
    }

    private void CopyPath(string? key)
    {
        var path = PathFor(key ?? string.Empty);
        if (path is null) return;
        Clipboard.SetText(path);
        _logger.Log("路径已复制到剪贴板", LogKind.Dim);
    }

    private void OpenPath(string? key)
    {
        var path = PathFor(key ?? string.Empty);
        if (path is null) return;
        try
        {
            if (key is "data") Directory.CreateDirectory(path);
            if (key is "hook") Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _logger.Log("打开失败：" + ex.Message, LogKind.Error);
        }
    }

    private void ChangeDataDir()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "选择数据目录",
            InitialDirectory = UserDataDir,
            Multiselect = false,
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) != true) return;

        var folder = Path.GetFullPath(dialog.FolderName);
        if (string.Equals(folder, UserDataDir, StringComparison.OrdinalIgnoreCase)) return;
        if (MessageBox.Show(
                $"将徽章列表和配置文件复制到：\n{folder}\n\n" +
                "并从此使用该目录。旧目录中的文件会保留为备份。\n\n继续？",
                "更改数据目录", MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            AppPaths.SetUserDataDir(folder);
            _logger.Log($"✓ 数据目录已切换到 {folder}", LogKind.Success);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.ToString(), "更改数据目录失败",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ResetDataDir()
    {
        if (!HasCustomDataDir)
        {
            MessageBox.Show("当前已经是默认目录。", "数据目录",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show("将数据目录恢复为默认位置？\n当前数据会复制回默认目录，重装程序也不会清掉。",
                "恢复默认数据目录", MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            AppPaths.SetUserDataDir(null);
            _logger.Log("数据目录已恢复为默认目录", LogKind.Dim);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.ToString(), "恢复数据目录失败",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RestartAsAdmin()
    {
        if (IsAdmin)
        {
            MessageBox.Show("当前已经是管理员权限。", "权限",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return;
            Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppPaths.AppDir,
            });
            if (Application.Current.MainWindow is MainWindow window)
                window.AllowClose();
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "无法提权",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
