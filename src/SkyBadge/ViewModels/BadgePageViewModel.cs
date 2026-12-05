using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using SkyBadge.Infrastructure;
using SkyBadge.Models;
using SkyBadge.Services;

namespace SkyBadge.ViewModels;

public sealed class BadgePageViewModel : ObservableObject
{
    private readonly LinksService _links;
    private readonly InjectionCoordinator _coordinator;
    private readonly StatusService _status;
    private readonly Logger _logger;
    private readonly DispatcherTimer _watcher;
    private readonly DispatcherTimer _clock;
    private bool _timingFilled;

    private string _searchText = string.Empty;
    private string _addName = string.Empty;
    private string _addUrl = string.Empty;
    private string _importText = string.Empty;
    private bool _fillingName;
    private bool _nameIsAuto;
    private BadgeEntry? _editing;
    private string _editName = string.Empty;
    private string _editUrl = string.Empty;
    private string _editDurationMinutes = string.Empty;
    private string _editDurationSeconds = string.Empty;
    private string _editCooldownMinutes = string.Empty;
    private string _editCooldownSeconds = string.Empty;
    private string _editHotkey = string.Empty;
    private string _iconSearch = string.Empty;
    private string? _editIconKey;
    private bool _editIconTouched;
    private bool _isEditing;
    private bool _iconPickerOpen;
    private ImageSource? _editPreview;
    private string _statusTitle = "正在检测游戏进程…";
    private string _statusDetail = "启动光遇并登录后，点「刷新」或直接点徽章注入。";
    private bool _isBusy;
    private bool _gameDetected;
    private bool _moduleLoaded;
    private (long mtime, long size)? _signature;
    private string? _badgesPath;

    public BadgePageViewModel()
    {
        _links = AppServices.Links;
        _coordinator = AppServices.Coordinator;
        _status = AppServices.Status;
        _logger = AppServices.Logger;

        ItemsView = CollectionViewSource.GetDefaultView(Items);
        ItemsView.Filter = FilterItem;
        IconLibrary = CollectionViewSource.GetDefaultView(BadgeIconLibrary.Catalog.ToList());
        IconLibrary.Filter = FilterLibrary;

        InjectCommand = new AsyncRelayCommand<BadgeEntry>(InjectAsync, _ => !IsBusy && (_moduleLoaded || AppServices.Debug.Enabled));
        DeleteCommand = new RelayCommand<BadgeEntry>(Delete, _ => !IsBusy);
        EditCommand = new RelayCommand<BadgeEntry>(Edit, _ => !IsBusy);
        SaveEditCommand = new RelayCommand(() => SaveEdit(), () => IsEditing);
        CancelEditCommand = new RelayCommand(CancelEdit, () => IsEditing);
        DeleteEditCommand = new RelayCommand(() => DeleteEdit(), () => IsEditing);
        ToggleIconPickerCommand = new RelayCommand(() => IconPickerOpen = !IconPickerOpen, () => IsEditing);
        ChooseStarCommand = new RelayCommand(ChooseStar, () => IsEditing);
        UploadIconCommand = new RelayCommand(UploadIcon, () => IsEditing);
        ChooseLibraryIconCommand = new RelayCommand<BadgeIcon>(ChooseLibraryIcon, _ => IsEditing);
        RestoreTimingCommand = new RelayCommand(RestoreTiming, () => IsEditing);
        ClearHotkeyCommand = new RelayCommand(() => EditHotkey = string.Empty, () => IsEditing);
        AdjustTimeCommand = new RelayCommand<string>(AdjustTime, _ => IsEditing);
        AddCommand = new RelayCommand(Add, () => !IsBusy);
        PasteCommand = new RelayCommand(Paste, () => !IsBusy);
        ShowTrashCommand = new RelayCommand(() => TrashRequested?.Invoke(this, EventArgs.Empty));
        ImportOpenCommand = new RelayCommand(() => ImportRequested?.Invoke(this, EventArgs.Empty), () => !IsBusy);
        RestoreTrashCommand = new RelayCommand<DeletedBadge>(RestoreTrash);
        PurgeTrashCommand = new RelayCommand<DeletedBadge>(RequestPurge);
        RefreshCommand = new AsyncRelayCommand(() => _status.RefreshAsync(), () => !IsBusy);
        InjectModuleCommand = new AsyncRelayCommand(
            _coordinator.InjectModuleAsync, () => !IsBusy && (_gameDetected || AppServices.Debug.Enabled));

        _coordinator.BusyChanged += OnBusyChanged;
        _status.Changed += OnStatusChanged;
        AppServices.Debug.Changed += (_, _) =>
            Application.Current?.Dispatcher.BeginInvoke(() => UpdateStatus(_status.Current));
        AppServices.Hotkeys.Pressed += OnHotkeyPressed;
        AppPaths.DataDirectoryChanged += OnDataDirectoryChanged;
        LoadBadges();
        UpdateStatus(_status.Current);

        _watcher = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _watcher.Tick += (_, _) => CheckExternalChange();
        _watcher.Start();
        _clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(32) };
        _clock.Tick += (_, _) => TickCycles();
    }

    public ObservableCollection<BadgeEntry> Items { get; } = new();
    public ObservableCollection<DeletedBadge> Trash { get; } = new();
    public bool TrashEmpty => Trash.Count == 0;
    public ICollectionView ItemsView { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetProperty(ref _searchText, value)) return;
            ItemsView.Refresh();
        }
    }

    public string AddName
    {
        get => _addName;
        set
        {
            if (!SetProperty(ref _addName, value)) return;
            if (!_fillingName) _nameIsAuto = false;
        }
    }

    public string AddUrl
    {
        get => _addUrl;
        set
        {
            if (!SetProperty(ref _addUrl, value)) return;
            ApplyRecognizedName();
        }
    }

    public string CountText => Items.Count.ToString();
    public bool IsEmpty => Items.Count == 0;

    public string StatusTitle
    {
        get => _statusTitle;
        private set => SetProperty(ref _statusTitle, value);
    }

    public string StatusDetail
    {
        get => _statusDetail;
        private set => SetProperty(ref _statusDetail, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value)) return;
            RaiseCommands();
        }
    }

    public ICommand InjectCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand SaveEditCommand { get; }
    public ICommand CancelEditCommand { get; }
    public ICommand DeleteEditCommand { get; }
    public ICommand ToggleIconPickerCommand { get; }
    public ICommand ChooseStarCommand { get; }
    public ICommand UploadIconCommand { get; }
    public ICommand ChooseLibraryIconCommand { get; }
    public ICommand RestoreTimingCommand { get; }
    public ICommand ClearHotkeyCommand { get; }
    public ICommand AdjustTimeCommand { get; }
    public ICollectionView IconLibrary { get; }
    public ICommand AddCommand { get; }
    public ICommand PasteCommand { get; }
    public ICommand ShowTrashCommand { get; }
    public ICommand RestoreTrashCommand { get; }
    public ICommand PurgeTrashCommand { get; }
    public event EventHandler? TrashRequested;
    public event EventHandler? ImportRequested;
    public event EventHandler? PurgeRequested;
    public DeletedBadge? PendingPurge { get; private set; }
    public ICommand ImportOpenCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand InjectModuleCommand { get; }

    public bool IsEditing
    {
        get => _isEditing;
        private set => SetProperty(ref _isEditing, value);
    }

    public bool IconPickerOpen
    {
        get => _iconPickerOpen;
        set => SetProperty(ref _iconPickerOpen, value);
    }

    public string EditName
    {
        get => _editName;
        set => SetProperty(ref _editName, value);
    }

    public string EditUrl
    {
        get => _editUrl;
        set => SetProperty(ref _editUrl, value);
    }

    public string EditId => _editing?.Id ?? string.Empty;

    public string EditDurationMinutes
    {
        get => _editDurationMinutes;
        set => SetProperty(ref _editDurationMinutes, value);
    }

    public string EditDurationSeconds
    {
        get => _editDurationSeconds;
        set => SetProperty(ref _editDurationSeconds, value);
    }

    public string EditCooldownMinutes
    {
        get => _editCooldownMinutes;
        set => SetProperty(ref _editCooldownMinutes, value);
    }

    public string EditCooldownSeconds
    {
        get => _editCooldownSeconds;
        set => SetProperty(ref _editCooldownSeconds, value);
    }

    public string EditHotkey
    {
        get => _editHotkey;
        set => SetProperty(ref _editHotkey, value);
    }

    public string ImportText
    {
        get => _importText;
        set => SetProperty(ref _importText, value);
    }

    public string IconSearch
    {
        get => _iconSearch;
        set
        {
            if (!SetProperty(ref _iconSearch, value)) return;
            IconLibrary.Refresh();
        }
    }

    public ImageSource? EditPreview
    {
        get => _editPreview;
        private set => SetProperty(ref _editPreview, value);
    }

    public bool ShowEditStar => EditPreview is null;

    private bool FilterItem(object item)
    {
        if (item is not BadgeEntry entry) return false;
        var query = SearchText.Trim();
        if (query.Length == 0) return true;
        return entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
               || entry.Url.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void LoadBadges()
    {
        var (book, path) = _links.Load();
        _badgesPath = path;
        _timingFilled = false;
        Items.Clear();
        foreach (var entry in book.Entries)
        {
            entry.UseCount = UsageFor(entry);
            if (!entry.TimingKnown)
            {
                ApplyCatalogTiming(entry);
                entry.TimingKnown = true;
                _timingFilled = true;
            }
            ApplyIcon(entry);
            Items.Add(entry);
        }
        _signature = AppPaths.Signature(path);
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        ItemsView.Refresh();
        if (_timingFilled || Items.Any(entry => entry.IdGenerated))
        {
            try
            {
                _badgesPath = _links.Save(Items, _badgesPath);
                _signature = AppPaths.Signature(_badgesPath);
            }
            catch (Exception ex)
            {
                _logger.Log($"写入徽章标识失败：{ex.Message}", LogKind.Warning);
            }
        }
        LoadTrash();
        BindAllHotkeys();
        _logger.Log($"已载入 {Items.Count} 个徽章（{path}）", LogKind.Dim);
    }

    private void LoadTrash()
    {
        Trash.Clear();
        foreach (var item in AppServices.Deleted.Snapshot())
            Trash.Add(item);
        OnPropertyChanged(nameof(TrashEmpty));
    }

    private void CheckExternalChange()
    {
        if (IsBusy) return;
        var current = AppPaths.Signature(_badgesPath);
        if (current == _signature) return;
        _logger.Log("检测到 badges.txt 被外部修改，已重新载入", LogKind.Dim);
        LoadBadges();
    }

    private void OnBusyChanged(object? sender, bool busy)
    {
        Application.Current?.Dispatcher.BeginInvoke(() => IsBusy = busy);
    }

    private void OnStatusChanged(object? sender, BadgeStatus status)
    {
        Application.Current?.Dispatcher.BeginInvoke(() => UpdateStatus(status));
    }

    private void OnDataDirectoryChanged(object? sender, EventArgs e)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            LoadBadges();
            _logger.Log("数据目录已切换，徽章列表已重新载入", LogKind.Dim);
        });
    }

    private void UpdateStatus(BadgeStatus status)
    {
        var detected = status.Pid > 0;
        var loaded = status.ModuleLoaded || status.Connected;
        if (_gameDetected != detected || _moduleLoaded != loaded)
        {
            _gameDetected = detected;
            _moduleLoaded = loaded;
            (InjectModuleCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            (InjectCommand as AsyncRelayCommand<BadgeEntry>)?.RaiseCanExecuteChanged();
        }

        if (AppServices.Debug.Enabled)
        {
            (InjectModuleCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            (InjectCommand as AsyncRelayCommand<BadgeEntry>)?.RaiseCanExecuteChanged();
            StatusTitle = "调试模式已开启。";
            StatusDetail = "不检查游戏是否启动，也不要求注入成功。这次的使用次数只临时显示，关掉调试模式后会清掉。";
            return;
        }

        foreach (var entry in Items)
            entry.ClearDebugUses();

        if (!detected)
        {
            StatusTitle = "请先启动光遇并登录。";
            StatusDetail = "未检测到 Sky.exe。启动游戏后点「刷新」，然后点击注入。";
        }
        else if (status.Connected)
        {
            StatusTitle = "游戏已连接，可以注入徽章。";
            StatusDetail = "保持游戏在前台，注入后轻动鼠标即可执行。";
        }
        else if (status.ModuleLoaded)
        {
            StatusTitle = "注入模块已加载，等待 Hook 连接。";
            StatusDetail = "首次点击徽章会自动安装 Hook；若一直等待，请重开游戏再试。";
        }
        else
        {
            StatusTitle = "检测到游戏，首次注入会自动加载模块。";
            StatusDetail = "如提示注入失败，请右键以管理员身份运行本程序。";
        }
    }

    private async Task InjectAsync(BadgeEntry? entry)
    {
        if (entry is null) return;
        if (!AppServices.Debug.Enabled)
        {
            if (AppServices.Injector.SkyPid(force: true) == 0)
            {
                MessageBox.Show("没检测到 Sky.exe。\n请先启动光遇并登录，然后再点徽章。",
                    "游戏没开", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!File.Exists(AppPaths.DllPath))
            {
                MessageBox.Show("sky_hook.dll 不在程序同目录。\n请把它和本程序放在一起。",
                    "缺少注入模块", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            if (!await _coordinator.InjectEntryAsync(entry)) return;
        }
        else if (AppServices.Injector.SkyPid(force: true) > 0 && File.Exists(AppPaths.DllPath))
        {
            await _coordinator.InjectEntryAsync(entry);
        }

        if (AppServices.Debug.Enabled)
            entry.AddDebugUse();
        else
            entry.UseCount = AppServices.Usage.Increment(entry.Id);
        entry.StartCycle();
        _clock.Start();
    }

    private void Add()
    {
        var name = AddName.Trim().Replace("\r", " ").Replace("\n", " ").Trim();
        var url = AddUrl.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show("给这个徽章起个名字吧。", "缺少名字",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (LinksService.ParseText(name).Count > 0 || name.StartsWith('#')
            || name.StartsWith("//", StringComparison.Ordinal))
        {
            MessageBox.Show("名字不能是链接，也不能以 # 或 // 开头。", "名字不可用",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var (ok, note) = LinksService.CheckUrl(url);
        if (!ok)
        {
            MessageBox.Show(note, "链接无效", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        if (!string.IsNullOrEmpty(note)
            && MessageBox.Show(note + "\n\n仍然添加？", "确认",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        if (Items.Any(e => e.Name == name))
        {
            MessageBox.Show("已经有同名徽章了，换个名字。", "重名",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Items.Any(e => e.Url == url))
        {
            MessageBox.Show("这个链接已经添加过了。", "重复链接",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var entry = new BadgeEntry(name, url);
        entry.UseCount = AppServices.Usage.Get(entry.Id);
        ApplyCatalogTiming(entry);
        entry.TimingKnown = true;
        ApplyIcon(entry);
        Items.Add(entry);
        try
        {
            _badgesPath = _links.Save(Items, _badgesPath);
        }
        catch (Exception ex)
        {
            Items.Remove(entry);
            MessageBox.Show(ex.ToString(), "保存失败",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        _signature = AppPaths.Signature(_badgesPath);
        _nameIsAuto = false;
        _fillingName = true;
        AddName = string.Empty;
        AddUrl = string.Empty;
        _fillingName = false;
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        ItemsView.Refresh();
        _logger.Log($"✓ 已添加：{name}", LogKind.Success);
    }

    private void Delete(BadgeEntry? entry)
    {
        if (entry is null) return;
        if (MessageBox.Show($"删除「{entry.Name}」？删除后进入最近删除，可在最近删除恢复。", "删除",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        RemoveEntry(entry);
    }

    private void Edit(BadgeEntry? entry)
    {
        if (entry is null) return;
        _editing = entry;
        EditName = entry.Name;
        EditUrl = entry.Url;
        WriteClock(entry.DurationSeconds, out var durationMinutes, out var durationSeconds);
        WriteClock(entry.CooldownSeconds, out var cooldownMinutes, out var cooldownSeconds);
        EditDurationMinutes = durationMinutes;
        EditDurationSeconds = durationSeconds;
        EditCooldownMinutes = cooldownMinutes;
        EditCooldownSeconds = cooldownSeconds;
        EditHotkey = entry.Hotkey ?? string.Empty;
        OnPropertyChanged(nameof(EditId));
        _editIconKey = AppServices.IconChoices.Get(entry.Url);
        _editIconTouched = false;
        RefreshEditPreview();
        IsEditing = true;
        IconPickerOpen = false;
        RaiseEditCommands();
        EditRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? EditRequested;

    public bool SaveEdit()
    {
        if (_editing is null) return false;
        var error = ValidateEdit(_editing, EditName, EditUrl);
        if (!string.IsNullOrEmpty(error))
        {
            if (error != "已取消保存。")
                MessageBox.Show(error, "无法保存", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        var durationOk = TryReadClock(EditDurationMinutes, EditDurationSeconds, out var duration, out var durationError);
        var cooldownOk = TryReadClock(EditCooldownMinutes, EditCooldownSeconds, out var cooldown, out var cooldownError);
        if (!durationOk || !cooldownOk)
        {
            MessageBox.Show(durationError ?? cooldownError ?? "时间填得不对。", "无法保存",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var hotkey = EditHotkey.Trim();
        if (!string.IsNullOrEmpty(hotkey))
        {
            var conflict = HotkeyConflict(_editing, hotkey);
            if (conflict is not null)
            {
                MessageBox.Show(conflict, "快捷键冲突", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        var entry = _editing;
        var oldName = entry.Name;
        var oldUrl = entry.Url;
        var oldDuration = entry.DurationSeconds;
        var oldCooldown = entry.CooldownSeconds;
        var oldHotkey = entry.Hotkey;
        entry.Name = EditName.Trim();
        entry.Url = EditUrl.Trim();
        entry.DurationSeconds = duration;
        entry.CooldownSeconds = cooldown;
        entry.Hotkey = string.IsNullOrEmpty(hotkey) ? null : hotkey;
        entry.TimingKnown = true;
        try
        {
            _badgesPath = _links.Save(Items, _badgesPath);
        }
        catch (Exception ex)
        {
            entry.Name = oldName;
            entry.Url = oldUrl;
            entry.DurationSeconds = oldDuration;
            entry.CooldownSeconds = oldCooldown;
            entry.Hotkey = oldHotkey;
            MessageBox.Show(ex.ToString(), "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }

        if (!string.Equals(oldUrl, entry.Url, StringComparison.Ordinal))
            AppServices.IconChoices.Move(oldUrl, entry.Url);
        if (!AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out var hotkeyError))
        {
            entry.Hotkey = oldHotkey;
            try { _badgesPath = _links.Save(Items, _badgesPath); } catch { }
            MessageBox.Show(hotkeyError ?? "快捷键已被其他程序占用。", "快捷键冲突",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (_editIconTouched)
            AppServices.IconChoices.Set(entry.Url, _editIconKey);
        ApplyIcon(entry);
        _signature = AppPaths.Signature(_badgesPath);
        ItemsView.Refresh();
        _logger.Log($"已更新：{entry.Name}", LogKind.Dim);
        CloseEdit();
        return true;
    }

    private void CancelEdit() => CloseEdit();

    public bool DeleteEdit()
    {
        if (_editing is null) return false;
        var entry = _editing;
        CloseEdit();
        RemoveEntry(entry);
        return true;
    }

    public void EndEdit() => CloseEdit();

    private void CloseEdit()
    {
        _editing = null;
        IconPickerOpen = false;
        IsEditing = false;
        OnPropertyChanged(nameof(EditId));
        RaiseEditCommands();
    }

    private string? ValidateEdit(BadgeEntry entry, string name, string url)
    {
        name = name.Trim().Replace("\r", " ").Replace("\n", " ").Trim();
        url = url.Trim();
        if (name.Length == 0) return "给这个徽章起个名字吧。";
        if (LinksService.ParseText(name).Count > 0 || name.StartsWith('#')
            || name.StartsWith("//", StringComparison.Ordinal))
            return "名字不能是链接，也不能以 # 或 // 开头。";
        var (ok, note) = LinksService.CheckUrl(url);
        if (!ok) return note;
        if (Items.Any(e => !ReferenceEquals(e, entry) && e.Name == name))
            return "已经有同名徽章了，换个名字。";
        if (Items.Any(e => !ReferenceEquals(e, entry) && e.Url == url))
            return "这个链接已经添加过了。";
        if (!string.IsNullOrEmpty(note)
            && MessageBox.Show(note + "\n\n仍然保存？", "确认",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return "已取消保存。";
        return null;
    }

    private void RemoveEntry(BadgeEntry entry)
    {
        var archived = new DeletedBadge
        {
            Id = entry.Id,
            Name = entry.Name,
            Url = entry.Url,
            IconKey = AppServices.IconChoices.Get(entry.Url),
            UseCount = entry.UseCount,
            CooldownSeconds = entry.CooldownSeconds,
            DurationSeconds = entry.DurationSeconds,
            Hotkey = entry.Hotkey,
            DeletedAt = DateTime.Now,
        };
        AppServices.Hotkeys.Release(entry.Id);
        Items.Remove(entry);
        try
        {
            _badgesPath = _links.Save(Items, _badgesPath);
        }
        catch (Exception ex)
        {
            Items.Add(entry);
            AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out _);
            MessageBox.Show(ex.ToString(), "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        _signature = AppPaths.Signature(_badgesPath);
        AppServices.Deleted.Add(archived);
        AppServices.Usage.Remove(entry.Id);
        AppServices.IconChoices.Remove(entry.Url);
        Trash.Insert(0, archived);
        OnPropertyChanged(nameof(TrashEmpty));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        ItemsView.Refresh();
        _logger.Log($"已移入最近删除：{entry.Name}", LogKind.Dim);
    }

    private void RestoreTrash(DeletedBadge? item)
    {
        if (item is null) return;
        if (Items.Any(entry => entry.Url == item.Url))
        {
            MessageBox.Show("这个链接已经在徽章列表里。", "无法恢复",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Items.Any(entry => entry.Name == item.Name))
        {
            MessageBox.Show("列表里已经有同名徽章，先改名再恢复。", "无法恢复",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var entry = new BadgeEntry(item.Name, item.Url, item.Id)
        {
            UseCount = item.UseCount,
            CooldownSeconds = item.CooldownSeconds,
            DurationSeconds = item.DurationSeconds,
            Hotkey = item.Hotkey,
            TimingKnown = true,
        };
        if (!string.IsNullOrWhiteSpace(entry.Hotkey))
        {
            var conflict = HotkeyConflict(entry, entry.Hotkey);
            if (conflict is not null)
            {
                MessageBox.Show(conflict + "\n已恢复徽章，但没有恢复快捷键。", "快捷键冲突",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                entry.Hotkey = null;
            }
        }
        if (item.UseCount > 0) AppServices.Usage.Set(item.Id, item.UseCount);
        if (!string.IsNullOrWhiteSpace(item.IconKey))
            AppServices.IconChoices.Set(item.Url, item.IconKey);
        ApplyIcon(entry);
        Items.Add(entry);
        try
        {
            _badgesPath = _links.Save(Items, _badgesPath);
        }
        catch (Exception ex)
        {
            Items.Remove(entry);
            AppServices.Usage.Remove(item.Id);
            AppServices.IconChoices.Remove(item.Url);
            MessageBox.Show(ex.ToString(), "恢复失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        _signature = AppPaths.Signature(_badgesPath);
        if (!string.IsNullOrWhiteSpace(entry.Hotkey))
            AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out _);
        AppServices.Deleted.Remove(item);
        Trash.Remove(item);
        OnPropertyChanged(nameof(TrashEmpty));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        ItemsView.Refresh();
        _logger.Log($"已恢复：{entry.Name}", LogKind.Success);
    }

    private void RequestPurge(DeletedBadge? item)
    {
        if (item is null) return;
        PendingPurge = item;
        PurgeRequested?.Invoke(this, EventArgs.Empty);
    }

    public void CancelPurge() => PendingPurge = null;

    public void CompletePurge()
    {
        var item = PendingPurge;
        PendingPurge = null;
        if (item is null) return;
        AppServices.Deleted.Remove(item);
        AppServices.Usage.Remove(item.Id);
        Trash.Remove(item);
        OnPropertyChanged(nameof(TrashEmpty));
        _logger.Log($"已彻底删除：{item.Name}", LogKind.Dim);
    }

    private int UsageFor(BadgeEntry entry)
    {
        var count = AppServices.Usage.Get(entry.Id);
        if (count > 0) return count;
        var legacy = AppServices.Usage.Get(entry.Url);
        if (legacy <= 0) return 0;
        AppServices.Usage.Set(entry.Id, legacy);
        AppServices.Usage.Remove(entry.Url);
        return legacy;
    }

    public bool CommitImport()
    {
        if (string.IsNullOrWhiteSpace(ImportText))
        {
            MessageBox.Show("先粘贴要导入的徽章。", "批量导入",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var parsed = LinksService.ParseText(ImportText.Replace("\r", string.Empty));
        var batch = new List<BadgeEntry>();
        var skipped = 0;
        foreach (var entry in parsed)
        {
            var (ok, _) = LinksService.CheckUrl(entry.Url);
            if (!ok || Items.Any(item => item.Url == entry.Url) || batch.Any(item => item.Url == entry.Url))
            {
                skipped++;
                continue;
            }

            var name = entry.Name.Trim();
            if (name.Length == 0) name = $"徽章 {Items.Count + batch.Count + 1}";
            var created = new BadgeEntry(UniqueName(name, batch), entry.Url);
            created.UseCount = AppServices.Usage.Get(created.Id);
            ApplyCatalogTiming(created);
            created.TimingKnown = true;
            ApplyIcon(created);
            batch.Add(created);
        }

        if (batch.Count == 0)
        {
            MessageBox.Show(skipped > 0
                    ? "这些徽章都已经在列表里，或链接无效。"
                    : "没有识别到徽章链接。每条写成名字一行、链接一行，或「名字 | 链接」。",
                "批量导入", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        foreach (var entry in batch) Items.Add(entry);
        try
        {
            _badgesPath = _links.Save(Items, _badgesPath);
        }
        catch (Exception ex)
        {
            foreach (var entry in batch) Items.Remove(entry);
            MessageBox.Show(ex.ToString(), "导入失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }

        _signature = AppPaths.Signature(_badgesPath);
        ImportText = string.Empty;
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        ItemsView.Refresh();
        _logger.Log($"已批量导入 {batch.Count} 个，跳过 {skipped} 个", LogKind.Success);
        return true;
    }

    private string UniqueName(string name, IReadOnlyList<BadgeEntry> batch)
    {
        bool Taken(string candidate)
            => Items.Any(item => item.Name == candidate) || batch.Any(item => item.Name == candidate);
        if (!Taken(name)) return name;
        for (var number = 2; number < 1000; number++)
        {
            var candidate = $"{name} {number}";
            if (!Taken(candidate)) return candidate;
        }
        return name + " " + Guid.NewGuid().ToString("N")[..4];
    }

    private void OnHotkeyPressed(string badgeId)
    {
        Application.Current?.Dispatcher.BeginInvoke(async () =>
        {
            var entry = Items.FirstOrDefault(item => item.Id == badgeId);
            if (entry is not null) await InjectAsync(entry);
        });
    }

    private void BindAllHotkeys()
    {
        AppServices.Hotkeys.Dispose();
        var problems = new List<string>();
        foreach (var entry in Items)
        {
            if (string.IsNullOrWhiteSpace(entry.Hotkey)) continue;
            if (!AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out var error) && error is not null)
                problems.Add($"「{entry.Name}」{error}");
        }

        if (problems.Count == 0) return;
        MessageBox.Show(string.Join("\n", problems), "快捷键冲突",
            MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    public string? DescribeHotkey(string gesture)
        => _editing is null ? null : HotkeyConflict(_editing, gesture);

    public string? HotkeyConflict(BadgeEntry entry, string gesture)
    {
        if (!HotkeyGesture.TryParse(gesture, out _, out var error)) return error;
        var other = Items.FirstOrDefault(item => !ReferenceEquals(item, entry) && HotkeyGesture.Same(item.Hotkey, gesture));
        if (other is not null) return $"快捷键与「{other.Name}」冲突。";
        return AppServices.Hotkeys.OtherProgramConflict(entry.Id, gesture);
    }

    private void TickCycles()
    {
        var alive = false;
        foreach (var entry in Items)
            if (entry.Tick()) alive = true;
        if (!alive) _clock.Stop();
    }

    private static void ApplyCatalogTiming(BadgeEntry entry)
    {
        if (!BadgeTiming.TryGet(BadgeCatalog.TrySku(entry.Url), out var cooldown, out var duration)) return;
        entry.CooldownSeconds = cooldown;
        entry.DurationSeconds = duration;
    }

    private void AdjustTime(string? step)
    {
        switch (step)
        {
            case "dm+": EditDurationMinutes = StepClock(EditDurationMinutes, 1); break;
            case "dm-": EditDurationMinutes = StepClock(EditDurationMinutes, -1); break;
            case "ds+": EditDurationSeconds = StepClock(EditDurationSeconds, 1); break;
            case "ds-": EditDurationSeconds = StepClock(EditDurationSeconds, -1); break;
            case "cm+": EditCooldownMinutes = StepClock(EditCooldownMinutes, 1); break;
            case "cm-": EditCooldownMinutes = StepClock(EditCooldownMinutes, -1); break;
            case "cs+": EditCooldownSeconds = StepClock(EditCooldownSeconds, 1); break;
            case "cs-": EditCooldownSeconds = StepClock(EditCooldownSeconds, -1); break;
        }
    }

    private static string StepClock(string text, int delta)
    {
        if (!string.IsNullOrWhiteSpace(text) && !int.TryParse(text.Trim(), out _))
            return text;
        var current = int.TryParse(text.Trim(), out var number) ? number : 0;
        return Math.Max(0, current + delta).ToString();
    }

    private void RestoreTiming()
    {
        if (!BadgeTiming.TryGet(BadgeCatalog.TrySku(EditUrl), out var cooldown, out var duration))
        {
            EditDurationMinutes = string.Empty;
            EditDurationSeconds = string.Empty;
            EditCooldownMinutes = string.Empty;
            EditCooldownSeconds = string.Empty;
            return;
        }

        WriteClock(duration, out var durationMinutes, out var durationSeconds);
        WriteClock(cooldown, out var cooldownMinutes, out var cooldownSeconds);
        EditDurationMinutes = durationMinutes;
        EditDurationSeconds = durationSeconds;
        EditCooldownMinutes = cooldownMinutes;
        EditCooldownSeconds = cooldownSeconds;
    }

    private static void WriteClock(int? total, out string minutes, out string seconds)
    {
        if (total is null)
        {
            minutes = string.Empty;
            seconds = string.Empty;
            return;
        }

        minutes = (total.Value / 60).ToString();
        seconds = (total.Value % 60).ToString();
    }

    private static bool TryReadClock(string minutesText, string secondsText, out int? total, out string? error)
    {
        minutesText = minutesText.Trim();
        secondsText = secondsText.Trim();
        if (minutesText.Length == 0 && secondsText.Length == 0)
        {
            total = null;
            error = null;
            return true;
        }

        if (minutesText.Length == 0) minutesText = "0";
        if (secondsText.Length == 0) secondsText = "0";
        if (!int.TryParse(minutesText, out var minutes) || minutes < 0
            || !int.TryParse(secondsText, out var seconds) || seconds < 0)
        {
            total = null;
            error = "时间请填 0 或更大的整数。空着表示不显示。";
            return false;
        }

        total = minutes * 60 + seconds;
        error = null;
        return true;
    }

    private static void ApplyIcon(BadgeEntry entry)
    {
        entry.Icon = BadgeIconLibrary.Resolve(entry.Url, AppServices.IconChoices.Get(entry.Url));
    }

    private void RefreshEditPreview()
    {
        EditPreview = _editIconKey == "star"
            ? null
            : BadgeIconLibrary.Resolve(EditUrl, _editIconKey);
        OnPropertyChanged(nameof(ShowEditStar));
    }

    private void ChooseStar()
    {
        _editIconTouched = true;
        _editIconKey = "star";
        IconPickerOpen = false;
        RefreshEditPreview();
    }

    private void ChooseLibraryIcon(BadgeIcon? icon)
    {
        if (icon is null) return;
        _editIconTouched = true;
        _editIconKey = icon.IsCustom || icon.Key.StartsWith("file:", StringComparison.Ordinal)
            ? icon.Key
            : "sku:" + icon.Key;
        IconPickerOpen = false;
        EditPreview = icon.Image;
        OnPropertyChanged(nameof(ShowEditStar));
    }

    private void UploadIcon()
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择徽章图标",
            Filter = "图片|*.png;*.jpg;*.jpeg",
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var key = BadgeIconLibrary.Import(dialog.FileName);
            if (key is null) return;
            _editIconTouched = true;
            _editIconKey = key;
            IconPickerOpen = false;
            RefreshEditPreview();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "上传失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool FilterLibrary(object item)
    {
        if (item is not BadgeIcon icon) return false;
        var query = IconSearch.Trim();
        if (query.Length == 0) return true;
        return icon.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
               || icon.Key.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void RaiseEditCommands()
    {
        (SaveEditCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (CancelEditCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (DeleteEditCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ToggleIconPickerCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ChooseStarCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (UploadIconCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ChooseLibraryIconCommand as RelayCommand<BadgeIcon>)?.RaiseCanExecuteChanged();
        (RestoreTimingCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ClearHotkeyCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (AdjustTimeCommand as RelayCommand<string>)?.RaiseCanExecuteChanged();
    }

    private void Paste()
    {
        try
        {
            var text = Clipboard.GetText().Trim();
            if (text.Length == 0) return;
            var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            var urls = new List<BadgeEntry>();
            foreach (var line in lines) urls.AddRange(LinksService.ParseText(line));
            if (urls.Count > 0)
            {
                AddUrl = urls[0].Url;
                var names = lines.Where(l => LinksService.ParseText(l).Count == 0)
                    .Select(l => l.Trim(' ', '-', '—', ':', '：')).ToList();
                if (names.Count > 0 && AddName.Length == 0 && !_nameIsAuto) AddName = names[0];
            }
            else
            {
                AddUrl = text;
            }
        }
        catch
        {
            // 剪贴板被占用时忽略
        }
    }

    private void ApplyRecognizedName()
    {
        var recognized = BadgeCatalog.TryRecognize(AddUrl);
        if (!string.IsNullOrEmpty(recognized))
        {
            if (AddName.Length > 0 && !_nameIsAuto) return;
            _fillingName = true;
            AddName = recognized;
            _fillingName = false;
            _nameIsAuto = true;
            return;
        }

        if (!_nameIsAuto) return;
        _fillingName = true;
        AddName = string.Empty;
        _fillingName = false;
        _nameIsAuto = false;
    }

    private void RaiseCommands()
    {
        (InjectCommand as AsyncRelayCommand<BadgeEntry>)?.RaiseCanExecuteChanged();
        (DeleteCommand as RelayCommand<BadgeEntry>)?.RaiseCanExecuteChanged();
        (EditCommand as RelayCommand<BadgeEntry>)?.RaiseCanExecuteChanged();
        (AddCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (PasteCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ImportOpenCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (RefreshCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        (InjectModuleCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
    }
}
