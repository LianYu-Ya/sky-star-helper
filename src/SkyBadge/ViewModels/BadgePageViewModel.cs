using System.Collections;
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

public enum BadgeSortMode
{
    Custom,
    Name,
    Added,
    Uses,
}

public sealed class BadgePageViewModel : ObservableObject
{
    private readonly LinksService _links;
    private readonly InjectionCoordinator _coordinator;
    private readonly StatusService _status;
    private readonly Logger _logger;
    private readonly DispatcherTimer _watcher;
    private readonly DispatcherTimer _clock;
    private bool _timingFilled;
    private bool _addedFilled;
    private BadgeSortMode _sortMode;
    private bool _sortDescending;
    private BadgeSortMode _listSortMode;
    private bool _listSortDescending;
    private bool _loadingBadges;
    private bool _isGridView;
    private bool _isMultiSelect;
    private int _selectedCount;
    private bool _batchUsing;
    private List<BadgeGroup> _groups = [];
    private GroupChoice? _selectedGroup;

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
    private string _hotkeyWarning = string.Empty;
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
        ListPageView = new ListCollectionView(ListItems) { Filter = FilterListPage };
        Items.CollectionChanged += OnBadgeItemsChanged;
        IconLibrary = CollectionViewSource.GetDefaultView(BadgeIconLibrary.Catalog.ToList());
        IconLibrary.Filter = FilterLibrary;

        InjectCommand = new AsyncRelayCommand<BadgeEntry>(async entry => { await InjectAsync(entry); }, _ => !IsBusy);
        DeleteCommand = new RelayCommand<BadgeEntry>(Delete, _ => !IsBusy);
        EditCommand = new RelayCommand<BadgeEntry>(Edit, _ => !IsBusy);
        SaveEditCommand = new RelayCommand(() => SaveEdit(), () => IsEditing);
        ShowHistoryCommand = new RelayCommand(ShowHistory, () => IsEditing);
        RestoreHistoryCommand = new RelayCommand<BadgeRevisionRow>(RestoreHistory);
        CancelEditCommand = new RelayCommand(CancelEdit, () => IsEditing);
        DeleteEditCommand = new RelayCommand(() => DeleteEdit(), () => IsEditing);
        ToggleIconPickerCommand = new RelayCommand(() => IconPickerOpen = !IconPickerOpen, () => IsEditing);
        ChooseStarCommand = new RelayCommand(ChooseStar, () => IsEditing);
        UploadIconCommand = new RelayCommand(UploadIcon, () => IsEditing);
        ChooseLibraryIconCommand = new RelayCommand<BadgeIcon>(ChooseLibraryIcon, _ => IsEditing);
        RestoreTimingCommand = new RelayCommand(RestoreTiming, () => IsEditing);
        ClearHotkeyCommand = new RelayCommand(() => EditHotkey = string.Empty, () => IsEditing);
        AdjustTimeCommand = new RelayCommand<string>(AdjustTime, _ => IsEditing);
        AddCommand = new RelayCommand(OpenAdd, () => !IsBusy);
        PasteCommand = new RelayCommand(Paste, () => !IsBusy);
        ShowTrashCommand = new RelayCommand(() => TrashRequested?.Invoke(this, EventArgs.Empty));
        ManageGroupsCommand = new RelayCommand(() => ManageGroupsRequested?.Invoke(this, EventArgs.Empty));
        ToggleSortDirectionCommand = new RelayCommand(ToggleSortDirection, () => !IsCustomSort);
        ImportOpenCommand = new RelayCommand(() => ImportRequested?.Invoke(this, EventArgs.Empty), () => !IsBusy);
        SetGridViewCommand = new RelayCommand<string>(mode => SetGridView(mode == "grid"));
        ToggleMultiSelectCommand = new RelayCommand(ToggleMultiSelect);
        CreateGroupCommand = new RelayCommand(() => CreateGroupRequested?.Invoke(this, EventArgs.Empty));
        AddSelectionToGroupCommand = new RelayCommand(() => AssignGroupsRequested?.Invoke(this, EventArgs.Empty), () => SelectedCount > 0 && _groups.Count > 0 && !IsBatchUsing);
        RemoveSelectionFromGroupCommand = new RelayCommand(RemoveSelectionFromGroup, () => SelectedCount > 0 && HasActiveGroup && !IsBatchUsing);
        UseSelectedCommand = new AsyncRelayCommand(UseSelectedAsync, () => SelectedCount > 0 && !IsBatchUsing);
        UseGroupCommand = new AsyncRelayCommand(UseGroupAsync, () => HasActiveGroup && !IsBatchUsing);
        RestoreTrashCommand = new RelayCommand<DeletedBadge>(RestoreTrash);
        PurgeTrashCommand = new RelayCommand<DeletedBadge>(RequestPurge);
        RefreshCommand = new AsyncRelayCommand(() => _status.RefreshAsync(), () => !IsBusy);
        InjectModuleCommand = new AsyncRelayCommand(
            _coordinator.InjectModuleAsync, () => !IsBusy && (_gameDetected || AppServices.Debug.Enabled));

        _coordinator.BusyChanged += OnBusyChanged;
        _status.Changed += OnStatusChanged;
        AppServices.Debug.Changed += (_, _) =>
            Application.Current?.Dispatcher.BeginInvoke(() => UpdateStatus(_status.Current, ready: true));
        AppServices.Hotkeys.Pressed += OnHotkeyPressed;
        AppServices.Hotkeys.Attached += BindAllHotkeys;
        AppPaths.DataDirectoryChanged += OnDataDirectoryChanged;
        (_sortMode, _sortDescending) = ReadSortMode(AppPaths.BadgeSortPath);
        if (File.Exists(AppPaths.BadgeListSortPath))
            (_listSortMode, _listSortDescending) = ReadSortMode(AppPaths.BadgeListSortPath);
        else
        {
            (_listSortMode, _listSortDescending) = (_sortMode, _sortDescending);
            WriteSortMode(AppPaths.BadgeListSortPath, _listSortMode, _listSortDescending);
        }
        _isGridView = ReadGridView();
        _groups = new BadgeGroupStore().Load();
        ReloadGroupChoices();
        LoadBadges();
        UpdateStatus(_status.Current);

        _watcher = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _watcher.Tick += (_, _) => CheckExternalChange();
        _watcher.Start();
        _clock = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        _clock.Tick += (_, _) => TickCycles();
    }

    public ObservableCollection<BadgeEntry> Items { get; } = new();
    public ObservableCollection<BadgeEntry> ListItems { get; } = new();
    public ObservableCollection<DeletedBadge> Trash { get; } = new();
    public bool TrashEmpty => Trash.Count == 0;
    public ICollectionView ItemsView { get; }
    public ListCollectionView ListPageView { get; }

    public static BadgePageViewModel Shared { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetProperty(ref _searchText, value)) return;
            ItemsView.Refresh();
            ListPageView.Refresh();
        }
    }

    public string AddName
    {
        get => _addName;
        set
        {
            if (!SetProperty(ref _addName, value)) return;
            if (!_fillingName) _nameIsAuto = false;
            if (_addNameMissing && _addName.Trim().Length > 0)
            {
                _addNameMissing = false;
                OnPropertyChanged(nameof(ShowNameError));
                OnPropertyChanged(nameof(NamePlaceholder));
            }
        }
    }

    public string AddUrl
    {
        get => _addUrl;
        set
        {
            if (!SetProperty(ref _addUrl, value)) return;
            if (_addUrlMissing && _addUrl.Trim().Length > 0)
            {
                _addUrlMissing = false;
                OnPropertyChanged(nameof(ShowUrlError));
                OnPropertyChanged(nameof(UrlPlaceholder));
            }
            if (_fillingUrl) return;
            ApplyRecognizedName();
            ReviewAddUrl();
        }
    }

    public int SortIndex
    {
        get => (int)_sortMode;
        set
        {
            if (value < 0) return;
            var mode = (BadgeSortMode)Math.Clamp(value, 0, 3);
            if (_sortMode == mode) return;
            _sortMode = mode;
            _sortDescending = false;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCustomSort));
            OnPropertyChanged(nameof(ShowSortDirection));
            OnPropertyChanged(nameof(SortDescending));
            OnPropertyChanged(nameof(SortDirectionTip));
            (ToggleSortDirectionCommand as RelayCommand)?.RaiseCanExecuteChanged();
            ApplyManageSort();
            WriteSortMode(AppPaths.BadgeSortPath, _sortMode, _sortDescending);
        }
    }

    public bool SortDescending => _sortDescending;

    public bool ShowSortDirection => _sortMode != BadgeSortMode.Custom;

    public string SortDirectionTip => _sortDescending ? "倒序" : "正序";

    public bool IsCustomSort => _sortMode == BadgeSortMode.Custom;

    public int ListSortIndex
    {
        get => (int)_listSortMode;
        set
        {
            if (value < 0) return;
            var mode = (BadgeSortMode)Math.Clamp(value, 0, 3);
            if (_listSortMode == mode) return;
            _listSortMode = mode;
            _listSortDescending = false;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ListShowSortDirection));
            OnPropertyChanged(nameof(ListSortDescending));
            OnPropertyChanged(nameof(ListSortDirectionTip));
            OnPropertyChanged(nameof(IsListCustomSort));
            ApplyListSort();
            WriteSortMode(AppPaths.BadgeListSortPath, _listSortMode, _listSortDescending);
        }
    }

    public bool ListSortDescending => _listSortDescending;

    public bool ListShowSortDirection => _listSortMode != BadgeSortMode.Custom;

    public string ListSortDirectionTip => _listSortDescending ? "倒序" : "正序";

    public bool IsListCustomSort => _listSortMode == BadgeSortMode.Custom;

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

    public bool ModuleReady => _moduleLoaded || AppServices.Debug.Enabled;

    public bool CanUseBadges => !IsBusy && ModuleReady;

    public bool StatusReady { get; private set; }

    public string InjectPromptMessage { get; private set; } = string.Empty;

    public bool InjectPromptCanInject { get; private set; }

    public event EventHandler? InjectPromptRequested;

    public Task PromptInjectModuleAsync() => _coordinator.InjectModuleAsync();

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value)) return;
            OnPropertyChanged(nameof(ModuleReady));
            OnPropertyChanged(nameof(CanUseBadges));
            RaiseCommands();
        }
    }

    public ICommand InjectCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand SaveEditCommand { get; }
    public ICommand ShowHistoryCommand { get; }
    public ICommand RestoreHistoryCommand { get; }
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
    public ICommand ManageGroupsCommand { get; }
    public event EventHandler? ManageGroupsRequested;
    public ICommand ToggleSortDirectionCommand { get; }
    public ICommand RestoreTrashCommand { get; }
    public ICommand PurgeTrashCommand { get; }
    public event EventHandler? TrashRequested;
    public event EventHandler? ImportRequested;
    public event EventHandler? AddRequested;
    public event EventHandler? PurgeRequested;
    public DeletedBadge? PendingPurge { get; private set; }
    public ICommand ImportOpenCommand { get; }
    public ICommand SetGridViewCommand { get; }
    public ICommand ToggleMultiSelectCommand { get; }
    public ICommand CreateGroupCommand { get; }
    public ICommand AddSelectionToGroupCommand { get; }
    public ICommand RemoveSelectionFromGroupCommand { get; }
    public ICommand UseSelectedCommand { get; }
    public ICommand UseGroupCommand { get; }
    public event EventHandler? CreateGroupRequested;
    public event EventHandler? AssignGroupsRequested;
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

    public string EditAddedText => _editing?.AddedText ?? string.Empty;

    public string EditModifiedText => _editing?.ModifiedText ?? string.Empty;

    public ObservableCollection<BadgeRevisionRow> EditHistory { get; } = new();

    public bool EditHistoryEmpty => EditHistory.Count == 0;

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
        set
        {
            SetProperty(ref _editHotkey, value);
            RefreshHotkeyWarning();
        }
    }

    public string HotkeyWarning
    {
        get => _hotkeyWarning;
        private set
        {
            if (!SetProperty(ref _hotkeyWarning, value)) return;
            OnPropertyChanged(nameof(HasHotkeyWarning));
        }
    }

    public bool HasHotkeyWarning => _hotkeyWarning.Length > 0;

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

    public bool IsGridView => _isGridView;

    public bool ShowList => !_isGridView;

    public bool IsMultiSelect
    {
        get => _isMultiSelect;
        private set
        {
            if (!SetProperty(ref _isMultiSelect, value)) return;
            OnPropertyChanged(nameof(MultiSelectAppearance));
        }
    }

    public Wpf.Ui.Controls.ControlAppearance MultiSelectAppearance =>
        _isMultiSelect ? Wpf.Ui.Controls.ControlAppearance.Primary : Wpf.Ui.Controls.ControlAppearance.Secondary;

    public int SelectedCount
    {
        get => _selectedCount;
        private set => SetProperty(ref _selectedCount, value);
    }

    public bool IsBatchUsing
    {
        get => _batchUsing;
        private set
        {
            if (!SetProperty(ref _batchUsing, value)) return;
            RaiseBatchCommands();
        }
    }

    public bool HasActiveGroup => !string.IsNullOrEmpty(SelectedGroup?.Id);

    public Wpf.Ui.Controls.ControlAppearance ListAppearance => _isGridView ? Wpf.Ui.Controls.ControlAppearance.Secondary : Wpf.Ui.Controls.ControlAppearance.Primary;

    public Wpf.Ui.Controls.ControlAppearance GridAppearance => _isGridView ? Wpf.Ui.Controls.ControlAppearance.Primary : Wpf.Ui.Controls.ControlAppearance.Secondary;

    public ObservableCollection<GroupChoice> GroupChoices { get; } = new();

    public GroupChoice? SelectedGroup
    {
        get => _selectedGroup;
        set
        {
            if (!SetProperty(ref _selectedGroup, value)) return;
            OnPropertyChanged(nameof(HasActiveGroup));
            ListPageView?.Refresh();
            RaiseBatchCommands();
        }
    }

    private bool FilterItem(object item)
    {
        if (item is not BadgeEntry entry) return false;
        return MatchesSearch(entry);
    }

    private bool FilterListPage(object item)
    {
        if (item is not BadgeEntry entry) return false;
        var groupId = SelectedGroup?.Id;
        if (!string.IsNullOrEmpty(groupId))
        {
            var group = _groups.FirstOrDefault(itemGroup => itemGroup.Id == groupId);
            if (group is null || !group.BadgeIds.Contains(entry.Id)) return false;
        }
        return MatchesSearch(entry);
    }

    private bool MatchesSearch(BadgeEntry entry)
    {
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
        _addedFilled = false;
        _loadingBadges = true;
        try
        {
        Items.Clear();
        var order = 0;
        foreach (var entry in book.Entries)
        {
            entry.UseCount = UsageFor(entry);
            if (!entry.AddedKnown)
            {
                entry.AddedAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(order);
                entry.AddedKnown = true;
                _addedFilled = true;
            }
            order++;
            if (!entry.TimingKnown)
            {
                ApplyCatalogTiming(entry);
                entry.TimingKnown = true;
                _timingFilled = true;
            }
            ApplyIcon(entry);
            Watch(entry);
            Items.Add(entry);
        }
        _signature = AppPaths.Signature(path);
        }
        finally
        {
            _loadingBadges = false;
        }
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        RebuildListItems();
        RefreshGroupLabels();
        ApplyManageSort();
        ApplyListSort();
        if (_timingFilled || _addedFilled || Items.Any(entry => entry.IdGenerated))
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
        Application.Current?.Dispatcher.BeginInvoke(() => UpdateStatus(status, ready: true));
    }

    private void OnDataDirectoryChanged(object? sender, EventArgs e)
    {
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            LoadBadges();
            _logger.Log("数据目录已切换，徽章列表已重新载入", LogKind.Dim);
        });
    }

    private void UpdateStatus(BadgeStatus status, bool ready = false)
    {
        if (ready && !StatusReady)
        {
            StatusReady = true;
            OnPropertyChanged(nameof(StatusReady));
        }

        var detected = status.Pid > 0;
        var loaded = status.ModuleLoaded || status.Connected;
        if (_gameDetected != detected || _moduleLoaded != loaded)
        {
            _gameDetected = detected;
            _moduleLoaded = loaded;
            OnPropertyChanged(nameof(ModuleReady));
            OnPropertyChanged(nameof(CanUseBadges));
            (InjectModuleCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            (InjectCommand as AsyncRelayCommand<BadgeEntry>)?.RaiseCanExecuteChanged();
        }

        OnPropertyChanged(nameof(ModuleReady));
        OnPropertyChanged(nameof(CanUseBadges));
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

    public void WakeClock() => _clock.Start();

    public async Task RefreshInjectPromptAsync()
    {
        await _status.RefreshAsync();
        FillInjectPrompt();
    }

    private void AskInjectPrompt()
    {
        FillInjectPrompt();
        InjectPromptRequested?.Invoke(this, EventArgs.Empty);
    }

    private void FillInjectPrompt()
    {
        if (AppServices.Injector.SkyPid(force: true) == 0)
        {
            InjectPromptMessage = "没检测到 Sky.exe。请先启动光遇并登录，然后点刷新，再注入。";
            InjectPromptCanInject = false;
        }
        else if (!File.Exists(AppPaths.DllPath))
        {
            InjectPromptMessage = "sky_hook.dll 不在程序同目录。请把它和本程序放在一起。";
            InjectPromptCanInject = false;
        }
        else if (CanUseBadges)
        {
            InjectPromptMessage = "已经注入，可以关闭这个窗口去使用徽章。";
            InjectPromptCanInject = false;
        }
        else
        {
            InjectPromptMessage = "还没有注入。注入之后才能使用徽章。";
            InjectPromptCanInject = true;
        }

        OnPropertyChanged(nameof(InjectPromptMessage));
        OnPropertyChanged(nameof(InjectPromptCanInject));
    }

    private async Task<bool> InjectAsync(BadgeEntry? entry, bool silent = false)
    {
        if (entry is null || entry.Celebrating) return false;
        if (!AppServices.Debug.Enabled)
        {
            if (!CanUseBadges)
            {
                if (!silent) AskInjectPrompt();
                return false;
            }
            if (!await _coordinator.InjectEntryAsync(entry)) return false;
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
        return true;
    }

    private async Task RunAutoAsync(BadgeEntry entry)
    {
        if (!ModuleReady)
        {
            entry.StopAuto();
            return;
        }
        var ok = await InjectAsync(entry, silent: true);
        if (!entry.AutoRunning) return;
        if (ok) entry.BeginAutoRetreat();
        else entry.DelayAuto(TimeSpan.FromSeconds(2));
    }

    private bool _addNameMissing;
    private bool _addUrlMissing;
    private bool _fillingUrl;
    private string _urlHint = string.Empty;
    private bool _urlHintIsError;
    private bool _urlHintIsWarn;
    private bool _urlAlreadyAdded;

    public bool ShowNameError => _addNameMissing && string.IsNullOrWhiteSpace(AddName);

    public bool ShowUrlError => _addUrlMissing && string.IsNullOrWhiteSpace(AddUrl);

    public string NamePlaceholder => _addNameMissing ? string.Empty : "请输入徽章名";

    public string UrlPlaceholder => _addUrlMissing ? string.Empty : "请输入徽章链接";

    public string UrlHint => _urlHint;

    public bool HasUrlHint => _urlHint.Length > 0;

    public bool UrlHintIsError => _urlHintIsError;

    public bool UrlHintIsWarn => _urlHintIsWarn;

    public bool UrlAlreadyAdded => _urlAlreadyAdded;

    private void OpenAdd()
    {
        _fillingName = true;
        AddName = string.Empty;
        AddUrl = string.Empty;
        _fillingName = false;
        _nameIsAuto = false;
        ClearAddFieldErrors();
        AddRequested?.Invoke(this, EventArgs.Empty);
    }

    public bool Add()
    {
        var name = AddName.Trim().Replace("\r", " ").Replace("\n", " ").Trim();
        var url = AddUrl.Trim();
        var nameMissing = name.Length == 0;
        var urlMissing = url.Length == 0;
        if (nameMissing || urlMissing)
        {
            if (nameMissing) AddName = string.Empty;
            if (urlMissing) AddUrl = string.Empty;
            _addNameMissing = nameMissing;
            _addUrlMissing = urlMissing;
            OnPropertyChanged(nameof(ShowNameError));
            OnPropertyChanged(nameof(ShowUrlError));
            OnPropertyChanged(nameof(NamePlaceholder));
            OnPropertyChanged(nameof(UrlPlaceholder));
            return false;
        }
        ClearAddFieldErrors();
        if (_urlHintIsError) return false;
        if (LinksService.ParseText(name).Count > 0 || name.StartsWith('#')
            || name.StartsWith("//", StringComparison.Ordinal))
        {
            MessageBox.Show("名字不能是链接，也不能以 # 或 // 开头。", "名字不可用",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (Items.Any(e => e.Name == name))
        {
            MessageBox.Show("已经有同名徽章了，换个名字。", "重名",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (_urlAlreadyAdded) return false;

        var entry = new BadgeEntry(name, url)
        {
            AddedAt = DateTime.UtcNow,
            AddedKnown = true,
        };
        entry.UseCount = AppServices.Usage.Get(entry.Id);
        ApplyCatalogTiming(entry);
        entry.TimingKnown = true;
        ApplyIcon(entry);
        Watch(entry);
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
            return false;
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
        return true;
    }

    private void ReviewAddUrl()
    {
        var text = _addUrl.Trim();
        if (text.Length == 0)
        {
            SetUrlHint(string.Empty, error: false, warn: false);
            SetUrlAlreadyAdded(false);
            return;
        }

        if (LinksService.TryAddScheme(text, out var withScheme))
        {
            _fillingUrl = true;
            AddUrl = withScheme;
            _fillingUrl = false;
            ApplyRecognizedName();
            ReviewAddUrl();
            if (!_urlHintIsError && !_urlHintIsWarn)
                SetUrlHint("已自动补上 https://", error: false, warn: false);
            return;
        }

        if (text.Any(char.IsWhiteSpace))
        {
            SetUrlHint("链接中包含空格或换行", error: true, warn: false);
            SetUrlAlreadyAdded(false);
            return;
        }

        if (!text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            SetUrlHint("不是 http/https 链接", error: true, warn: false);
            SetUrlAlreadyAdded(false);
            return;
        }

        SetUrlAlreadyAdded(Items.Any(entry => string.Equals(entry.Url, text, StringComparison.OrdinalIgnoreCase)));
        if (_urlAlreadyAdded)
        {
            SetUrlHint("此链接已添加", error: true, warn: false);
            return;
        }

        if (!text.Contains(LinksService.SkyHost, StringComparison.OrdinalIgnoreCase))
        {
            SetUrlHint($"主机不是 {LinksService.SkyHost}，确认这是光遇徽章链接", error: false, warn: true);
            return;
        }

        if (!text.Contains("?s=", StringComparison.OrdinalIgnoreCase))
        {
            SetUrlHint("缺少 s= 参数，可能不是完整的徽章链接", error: false, warn: true);
            return;
        }

        SetUrlHint(string.Empty, error: false, warn: false);
    }

    private void SetUrlAlreadyAdded(bool added)
    {
        if (_urlAlreadyAdded == added) return;
        _urlAlreadyAdded = added;
        OnPropertyChanged(nameof(UrlAlreadyAdded));
    }

    private void SetUrlHint(string hint, bool error, bool warn)
    {
        if (_urlHint == hint && _urlHintIsError == error && _urlHintIsWarn == warn) return;
        _urlHint = hint;
        _urlHintIsError = error;
        _urlHintIsWarn = warn;
        OnPropertyChanged(nameof(UrlHint));
        OnPropertyChanged(nameof(HasUrlHint));
        OnPropertyChanged(nameof(UrlHintIsError));
        OnPropertyChanged(nameof(UrlHintIsWarn));
    }

    private void ClearAddFieldErrors()
    {
        if (!_addNameMissing && !_addUrlMissing) return;
        _addNameMissing = false;
        _addUrlMissing = false;
        OnPropertyChanged(nameof(ShowNameError));
        OnPropertyChanged(nameof(ShowUrlError));
        OnPropertyChanged(nameof(NamePlaceholder));
        OnPropertyChanged(nameof(UrlPlaceholder));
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
        OnPropertyChanged(nameof(EditAddedText));
        OnPropertyChanged(nameof(EditModifiedText));
        _editIconKey = AppServices.IconChoices.Get(entry.Url);
        _editIconTouched = false;
        RefreshEditPreview();
        IsEditing = true;
        IconPickerOpen = false;
        RaiseEditCommands();
        EditRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? EditRequested;
    public event EventHandler? HistoryRequested;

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
        var oldIcon = AppServices.IconChoices.Get(entry.Url);
        var oldModified = entry.ModifiedAt;
        var newName = EditName.Trim();
        var newUrl = EditUrl.Trim();
        var newHotkey = string.IsNullOrEmpty(hotkey) ? null : hotkey;
        var contentChanged = oldName != newName
            || !string.Equals(oldUrl, newUrl, StringComparison.Ordinal)
            || oldDuration != duration
            || oldCooldown != cooldown;
        var iconChanged = _editIconTouched && !string.Equals(oldIcon, _editIconKey, StringComparison.Ordinal);
        var hotkeyChanged = !string.Equals(oldHotkey ?? string.Empty, newHotkey ?? string.Empty, StringComparison.Ordinal);
        var changed = contentChanged || iconChanged || hotkeyChanged;
        entry.Name = newName;
        entry.Url = newUrl;
        entry.DurationSeconds = duration;
        entry.CooldownSeconds = cooldown;
        entry.Hotkey = newHotkey;
        entry.TimingKnown = true;
        if (changed)
            entry.ModifiedAt = DateTime.UtcNow;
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
            entry.ModifiedAt = oldModified;
            MessageBox.Show(ex.ToString(), "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }

        if (!string.Equals(oldUrl, entry.Url, StringComparison.Ordinal))
            AppServices.IconChoices.Move(oldUrl, entry.Url);
        if (!AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out var hotkeyError))
        {
            entry.Hotkey = oldHotkey;
            if (!contentChanged)
                entry.ModifiedAt = oldModified;
            try { _badgesPath = _links.Save(Items, _badgesPath); } catch { }
            entry.HotkeyWarning = AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out var restoreError)
                ? null
                : restoreError;
            if (contentChanged)
                PushPrevious(entry, oldModified, oldName, oldUrl, oldIcon, oldCooldown, oldDuration, oldHotkey);
            MessageBox.Show(hotkeyError ?? "快捷键已被其他程序占用。", "快捷键冲突",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        entry.HotkeyWarning = null;
        if (_editIconTouched)
            AppServices.IconChoices.Set(entry.Url, _editIconKey);
        if (changed)
            PushPrevious(entry, oldModified, oldName, oldUrl, oldIcon, oldCooldown, oldDuration, oldHotkey);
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
        OnPropertyChanged(nameof(EditAddedText));
        OnPropertyChanged(nameof(EditModifiedText));
        RaiseEditCommands();
    }

    private void ShowHistory()
    {
        if (_editing is null) return;
        ReloadEditHistory();
        HistoryRequested?.Invoke(this, EventArgs.Empty);
    }

    public void ReloadEditHistory()
    {
        EditHistory.Clear();
        if (_editing is null)
        {
            OnPropertyChanged(nameof(EditHistoryEmpty));
            return;
        }

        var currentIcon = AppServices.IconChoices.Get(_editing.Url);
        foreach (var revision in AppServices.History.For(_editing.Id))
        {
            var same = RevisionMatches(_editing, currentIcon, revision);
            EditHistory.Add(new BadgeRevisionRow
            {
                Revision = revision,
                WhenText = FormatHistoryStamp(revision.SavedAt) + " 的内容",
                Summary = same ? "与当前相同" : DescribeRevision(revision, _editing, currentIcon),
                CanRestore = !same,
            });
        }
        OnPropertyChanged(nameof(EditHistoryEmpty));
    }

    private void RestoreHistory(BadgeRevisionRow? row)
    {
        if (row is not { CanRestore: true } || _editing is null) return;
        var entry = _editing;
        var revision = row.Revision;
        if (!string.Equals(revision.BadgeId, entry.Id, StringComparison.OrdinalIgnoreCase)) return;
        var error = ValidateEdit(entry, revision.Name, revision.Url);
        if (!string.IsNullOrEmpty(error))
        {
            if (error != "已取消保存。")
                MessageBox.Show(error, "无法恢复", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var oldName = entry.Name;
        var oldUrl = entry.Url;
        var oldDuration = entry.DurationSeconds;
        var oldCooldown = entry.CooldownSeconds;
        var oldHotkey = entry.Hotkey;
        var oldIcon = AppServices.IconChoices.Get(entry.Url);
        var oldModified = entry.ModifiedAt;
        var restoreHotkey = string.IsNullOrWhiteSpace(revision.Hotkey) ? null : revision.Hotkey.Trim();
        string? hotkeyNote = null;
        if (!string.IsNullOrEmpty(restoreHotkey))
        {
            hotkeyNote = HotkeyConflict(entry, restoreHotkey);
            if (hotkeyNote is not null)
                restoreHotkey = oldHotkey;
        }
        entry.Name = revision.Name;
        entry.Url = revision.Url;
        entry.DurationSeconds = revision.DurationSeconds;
        entry.CooldownSeconds = revision.CooldownSeconds;
        entry.Hotkey = restoreHotkey;
        entry.TimingKnown = true;
        entry.ModifiedAt = DateTime.UtcNow;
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
            entry.ModifiedAt = oldModified;
            MessageBox.Show(ex.ToString(), "恢复失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (!string.Equals(oldUrl, entry.Url, StringComparison.Ordinal))
            AppServices.IconChoices.Remove(oldUrl);
        AppServices.IconChoices.Set(entry.Url, revision.IconKey);
        if (hotkeyNote is not null)
        {
            entry.HotkeyWarning = AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out _)
                ? null
                : entry.HotkeyWarning;
            MessageBox.Show(hotkeyNote + "\n其余内容已恢复，快捷键保持原样。",
                "快捷键冲突", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else if (!AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out var hotkeyError))
        {
            entry.Hotkey = oldHotkey;
            entry.HotkeyWarning = AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out var restoreError)
                ? null
                : restoreError;
            try { _badgesPath = _links.Save(Items, _badgesPath); } catch { }
            MessageBox.Show((hotkeyError ?? "快捷键已被其他程序占用。") + "\n其余内容已恢复。",
                "快捷键冲突", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else
        {
            entry.HotkeyWarning = null;
        }

        PushPrevious(entry, oldModified, oldName, oldUrl, oldIcon, oldCooldown, oldDuration, oldHotkey);
        ApplyIcon(entry);
        EditName = entry.Name;
        EditUrl = entry.Url;
        WriteClock(entry.DurationSeconds, out var durationMinutes, out var durationSeconds);
        WriteClock(entry.CooldownSeconds, out var cooldownMinutes, out var cooldownSeconds);
        EditDurationMinutes = durationMinutes;
        EditDurationSeconds = durationSeconds;
        EditCooldownMinutes = cooldownMinutes;
        EditCooldownSeconds = cooldownSeconds;
        EditHotkey = entry.Hotkey ?? string.Empty;
        _editIconKey = AppServices.IconChoices.Get(entry.Url);
        _editIconTouched = false;
        RefreshEditPreview();
        OnPropertyChanged(nameof(EditModifiedText));
        _signature = AppPaths.Signature(_badgesPath);
        ItemsView.Refresh();
        ListPageView.Refresh();
        ReloadEditHistory();
        _logger.Log($"已恢复：{entry.Name}", LogKind.Dim);
    }

    private static void PushPrevious(
        BadgeEntry entry,
        DateTime? savedAt,
        string name,
        string url,
        string? iconKey,
        int? cooldown,
        int? duration,
        string? hotkey)
    {
        AppServices.History.Push(new BadgeRevision
        {
            BadgeId = entry.Id,
            SavedAt = savedAt ?? (entry.AddedKnown ? entry.AddedAt : DateTime.UtcNow),
            Name = name,
            Url = url,
            IconKey = iconKey,
            CooldownSeconds = cooldown,
            DurationSeconds = duration,
            Hotkey = hotkey,
        });
    }

    private static bool RevisionMatches(BadgeEntry entry, string? iconKey, BadgeRevision revision)
        => entry.Name == revision.Name
           && string.Equals(entry.Url, revision.Url, StringComparison.Ordinal)
           && entry.DurationSeconds == revision.DurationSeconds
           && entry.CooldownSeconds == revision.CooldownSeconds
           && string.Equals(entry.Hotkey ?? string.Empty, revision.Hotkey ?? string.Empty, StringComparison.Ordinal)
           && string.Equals(iconKey ?? string.Empty, revision.IconKey ?? string.Empty, StringComparison.Ordinal);

    private static string DescribeRevision(BadgeRevision revision, BadgeEntry current, string? currentIcon)
    {
        var lines = new List<string>();
        if (revision.Name != current.Name)
            lines.Add("名称 " + revision.Name);
        if (!string.Equals(revision.Url, current.Url, StringComparison.Ordinal))
            lines.Add("链接 " + Shorten(revision.Url));
        if (revision.DurationSeconds != current.DurationSeconds)
            lines.Add("持续 " + ClockText(revision.DurationSeconds));
        if (revision.CooldownSeconds != current.CooldownSeconds)
            lines.Add("冷却 " + ClockText(revision.CooldownSeconds));
        if (!string.Equals(revision.Hotkey ?? string.Empty, current.Hotkey ?? string.Empty, StringComparison.Ordinal))
            lines.Add(string.IsNullOrWhiteSpace(revision.Hotkey) ? "快捷键 无" : "快捷键 " + revision.Hotkey);
        if (!string.Equals(revision.IconKey ?? string.Empty, currentIcon ?? string.Empty, StringComparison.Ordinal))
            lines.Add("图标不同");
        return lines.Count == 0 ? "与当前相同" : string.Join("\n", lines);
    }

    private static string ClockText(int? total)
    {
        if (total is null) return "未设置";
        if (total == 0) return "无";
        var minutes = total.Value / 60;
        var seconds = total.Value % 60;
        if (minutes == 0) return seconds + "秒";
        if (seconds == 0) return minutes + "分";
        return $"{minutes}分{seconds}秒";
    }

    private static string Shorten(string text)
        => text.Length <= 42 ? text : text[..42] + "…";

    private static string FormatHistoryStamp(DateTime at)
    {
        var local = at.Kind == DateTimeKind.Utc ? at.ToLocalTime() : at;
        return local.ToString("yyyy/M/d HH:mm");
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
            AddedAt = entry.AddedAt,
            ModifiedAt = entry.ModifiedAt,
            DeletedAt = DateTime.Now,
        };
        AppServices.Hotkeys.Release(entry.Id);
        foreach (var group in _groups)
            group.BadgeIds.Remove(entry.Id);
        SaveGroups();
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
            AddedAt = item.AddedAt == default ? DateTime.UtcNow : item.AddedAt,
            AddedKnown = true,
            ModifiedAt = item.ModifiedAt,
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
        Watch(entry);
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
            var created = new BadgeEntry(UniqueName(name, batch), entry.Url)
            {
                AddedAt = entry.AddedKnown ? entry.AddedAt : DateTime.UtcNow.AddTicks(batch.Count),
                AddedKnown = true,
            };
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

        foreach (var entry in batch)
        {
            Watch(entry);
            Items.Add(entry);
        }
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
        if (badgeId == WheelStore.HotkeyId) return;
        Application.Current?.Dispatcher.BeginInvoke(async () =>
        {
            var entry = Items.FirstOrDefault(item => item.Id == badgeId);
            if (entry is not null) await InjectAsync(entry);
        });
    }

    public Task<bool> UseBadgeAsync(BadgeEntry entry) => InjectAsync(entry);

    private void BindAllHotkeys()
    {
        if (!AppServices.Hotkeys.IsAttached)
        {
            foreach (var entry in Items)
                entry.HotkeyWarning = null;
            return;
        }

        WheelStore.EnsureLoaded();
        AppServices.Hotkeys.Dispose();
        foreach (var entry in Items)
        {
            if (string.IsNullOrWhiteSpace(entry.Hotkey))
            {
                entry.HotkeyWarning = null;
                continue;
            }

            var conflict = HotkeyConflict(entry, entry.Hotkey);
            entry.HotkeyWarning = conflict
                ?? (AppServices.Hotkeys.TryBind(entry.Id, entry.Hotkey, out var error) ? null : error ?? "快捷键无法注册。");
        }

        WheelStore.Rebind();
    }

    public string? DescribeHotkey(string gesture)
        => _editing is null ? null : HotkeyConflict(_editing, gesture);

    private void RefreshHotkeyWarning()
    {
        var hotkey = _editHotkey.Trim();
        HotkeyWarning = hotkey.Length == 0 || _editing is null
            ? string.Empty
            : HotkeyConflict(_editing, hotkey) ?? string.Empty;
    }

    public string? HotkeyConflict(BadgeEntry entry, string gesture)
    {
        if (!HotkeyGesture.TryParse(gesture, out _, out var error)) return error;
        if (HotkeyGesture.Same(WheelStore.Hotkey, gesture)) return "快捷键与快捷使用冲突。";
        var other = Items.FirstOrDefault(item => !ReferenceEquals(item, entry) && HotkeyGesture.Same(item.Hotkey, gesture));
        if (other is not null) return $"快捷键与「{other.Name}」冲突。";
        return AppServices.Hotkeys.OtherProgramConflict(entry.Id, gesture);
    }

    private void TickCycles()
    {
        var alive = false;
        var now = DateTime.Now;
        foreach (var entry in Items)
        {
            if (entry.Tick()) alive = true;
            if (entry.AutoRunning)
            {
                if (!ModuleReady)
                {
                    entry.StopAuto();
                    continue;
                }
                alive = true;
                entry.AdvanceAuto(now);
                if (!entry.Celebrating && entry.TakeAutoFire(now))
                    _ = RunAutoAsync(entry);
            }
            if (!entry.TakeCoolingEnded()) continue;
            var finished = entry;
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Render, finished.RefreshCycle);
        }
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
        (ShowHistoryCommand as RelayCommand)?.RaiseCanExecuteChanged();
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

    private void OnBadgeItemsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (_loadingBadges) return;
        switch (e.Action)
        {
            case System.Collections.Specialized.NotifyCollectionChangedAction.Add:
                if (e.NewItems is null) return;
                foreach (BadgeEntry entry in e.NewItems)
                {
                    if (!ListItems.Contains(entry)) ListItems.Add(entry);
                }
                SaveListOrder();
                break;
            case System.Collections.Specialized.NotifyCollectionChangedAction.Remove:
                if (e.OldItems is null) return;
                foreach (BadgeEntry entry in e.OldItems)
                    ListItems.Remove(entry);
                SaveListOrder();
                break;
            case System.Collections.Specialized.NotifyCollectionChangedAction.Reset:
                RebuildListItems();
                break;
        }
    }

    private void RebuildListItems()
    {
        var saved = ReadListOrder();
        var pending = Items.ToList();
        var ordered = new List<BadgeEntry>();
        if (saved.Count > 0)
        {
            var map = pending.ToDictionary(entry => entry.Id);
            foreach (var id in saved)
            {
                if (!map.Remove(id, out var entry)) continue;
                ordered.Add(entry);
            }
            ordered.AddRange(map.Values);
        }
        else
        {
            ordered.AddRange(pending);
        }

        ListItems.Clear();
        foreach (var entry in ordered)
            ListItems.Add(entry);

        var ids = ordered.Select(entry => entry.Id).ToArray();
        if (!ids.SequenceEqual(saved))
            SaveListOrder();
    }

    private static List<string> ReadListOrder()
    {
        try
        {
            return File.ReadAllLines(AppPaths.BadgeListOrderPath)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0)
                .ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }

    public void SaveListOrder()
    {
        try
        {
            var path = AppPaths.BadgeListOrderPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllLines(path, ListItems.Select(entry => entry.Id));
        }
        catch (Exception ex)
        {
            _logger.Log("保存列表顺序失败：" + ex.Message, LogKind.Warning);
        }
    }

    public bool ShiftListBadge(BadgeEntry source, BadgeEntry target, bool placeAfter)
    {
        if (_listSortMode != BadgeSortMode.Custom || ReferenceEquals(source, target)) return false;
        var from = ListItems.IndexOf(source);
        var to = ListItems.IndexOf(target);
        if (from < 0 || to < 0) return false;
        if (placeAfter) to++;
        if (from < to) to--;
        if (from == to) return false;
        ListItems.Move(from, to);
        return true;
    }

    public void RestoreListOrder(IReadOnlyList<BadgeEntry> order)
    {
        for (var index = 0; index < order.Count; index++)
        {
            var current = ListItems.IndexOf(order[index]);
            if (current >= 0 && current != index) ListItems.Move(current, index);
        }
    }

    public bool ShiftBadge(BadgeEntry source, BadgeEntry target, bool placeAfter)
    {
        if (_sortMode != BadgeSortMode.Custom || ReferenceEquals(source, target)) return false;
        var from = Items.IndexOf(source);
        var to = Items.IndexOf(target);
        if (from < 0 || to < 0) return false;
        if (placeAfter) to++;
        if (from < to) to--;
        if (from == to) return false;
        Items.Move(from, to);
        return true;
    }

    public void ToggleSortDirection()
    {
        if (_sortMode == BadgeSortMode.Custom) return;
        _sortDescending = !_sortDescending;
        OnPropertyChanged(nameof(SortDescending));
        OnPropertyChanged(nameof(SortDirectionTip));
        ApplyManageSort();
        WriteSortMode(AppPaths.BadgeSortPath, _sortMode, _sortDescending);
    }

    public void ToggleListSortDirection()
    {
        if (_listSortMode == BadgeSortMode.Custom) return;
        _listSortDescending = !_listSortDescending;
        OnPropertyChanged(nameof(ListSortDescending));
        OnPropertyChanged(nameof(ListSortDirectionTip));
        ApplyListSort();
        WriteSortMode(AppPaths.BadgeListSortPath, _listSortMode, _listSortDescending);
    }

    public void RestoreBadgeOrder(IReadOnlyList<BadgeEntry> order)
    {
        for (var index = 0; index < order.Count; index++)
        {
            var current = Items.IndexOf(order[index]);
            if (current >= 0 && current != index) Items.Move(current, index);
        }
    }

    public void SaveBadgeOrder()
    {
        try
        {
            _badgesPath = _links.Save(Items, _badgesPath);
            _signature = AppPaths.Signature(_badgesPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.ToString(), "保存顺序失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ApplyManageSort() => SortView(ItemsView, _sortMode, _sortDescending);

    private void ApplyListSort() => SortView(ListPageView, _listSortMode, _listSortDescending);

    private static void SortView(ICollectionView? view, BadgeSortMode mode, bool descending)
    {
        if (view is not ListCollectionView list) return;
        using (list.DeferRefresh())
        {
            list.SortDescriptions.Clear();
            list.IsLiveSorting = false;
            list.LiveSortingProperties.Clear();
            if (mode == BadgeSortMode.Uses)
            {
                list.CustomSort = null;
                var direction = descending ? ListSortDirection.Descending : ListSortDirection.Ascending;
                list.SortDescriptions.Add(new SortDescription(nameof(BadgeEntry.ShownUseCount), direction));
                list.SortDescriptions.Add(new SortDescription(nameof(BadgeEntry.Name), ListSortDirection.Ascending));
                list.LiveSortingProperties.Add(nameof(BadgeEntry.ShownUseCount));
                list.IsLiveSorting = true;
                return;
            }

            list.CustomSort = mode == BadgeSortMode.Custom
                ? null
                : new BadgeOrder(mode, descending);
        }
    }

    private static (BadgeSortMode Mode, bool Descending) ReadSortMode(string path)
    {
        try
        {
            var text = File.ReadAllText(path).Trim();
            var parts = text.Split(':');
            var mode = parts[0] switch
            {
                "name" => BadgeSortMode.Name,
                "added" => BadgeSortMode.Added,
                "uses" => BadgeSortMode.Uses,
                _ => BadgeSortMode.Custom,
            };
            var descending = mode != BadgeSortMode.Custom && (parts.Length > 1
                ? parts[1] == "desc"
                : mode is BadgeSortMode.Added or BadgeSortMode.Uses);
            return (mode, descending);
        }
        catch (Exception)
        {
            return (BadgeSortMode.Custom, false);
        }
    }

    private void WriteSortMode(string path, BadgeSortMode mode, bool descending)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var name = mode switch
            {
                BadgeSortMode.Name => "name",
                BadgeSortMode.Added => "added",
                BadgeSortMode.Uses => "uses",
                _ => "custom",
            };
            var direction = mode == BadgeSortMode.Custom || !descending ? ":asc" : ":desc";
            File.WriteAllText(path, name + direction);
        }
        catch (Exception ex)
        {
            _logger.Log("保存排序失败：" + ex.Message, LogKind.Warning);
        }
    }

    private sealed class BadgeOrder(BadgeSortMode mode, bool descending) : IComparer
    {
        public int Compare(object? x, object? y)
        {
            if (x is not BadgeEntry left || y is not BadgeEntry right) return 0;
            var compared = mode switch
            {
                BadgeSortMode.Name => string.Compare(left.Name, right.Name, StringComparison.CurrentCultureIgnoreCase),
                BadgeSortMode.Added => left.AddedAt.CompareTo(right.AddedAt),
                BadgeSortMode.Uses => left.ShownUseCount.CompareTo(right.ShownUseCount),
                _ => 0,
            };
            if (descending) compared = -compared;
            if (compared != 0) return compared;
            compared = string.Compare(left.Name, right.Name, StringComparison.CurrentCultureIgnoreCase);
            return compared != 0 ? compared : string.CompareOrdinal(left.Id, right.Id);
        }
    }

    private void Watch(BadgeEntry entry) =>
        entry.SelectionChanged += _ =>
        {
            SelectedCount = Items.Count(item => item.IsSelected);
            RaiseBatchCommands();
        };

    private void SetGridView(bool grid)
    {
        if (_isGridView == grid) return;
        _isGridView = grid;
        OnPropertyChanged(nameof(IsGridView));
        OnPropertyChanged(nameof(ShowList));
        OnPropertyChanged(nameof(ListAppearance));
        OnPropertyChanged(nameof(GridAppearance));
        try
        {
            var path = AppPaths.BadgeViewPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, grid ? "grid" : "list");
        }
        catch (Exception)
        {
        }
    }

    private static bool ReadGridView()
    {
        try
        {
            return File.ReadAllText(AppPaths.BadgeViewPath).Trim() == "grid";
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void SelectOnly(BadgeEntry entry)
    {
        var select = !entry.IsSelected;
        foreach (var item in Items)
            item.IsSelected = select && ReferenceEquals(item, entry);
    }

    private void ToggleMultiSelect()
    {
        IsMultiSelect = !IsMultiSelect;
        if (IsMultiSelect) return;
        foreach (var entry in Items)
            entry.IsSelected = false;
        SelectedCount = 0;
        RaiseBatchCommands();
    }

    public bool CreateGroup(string name, bool includeSelection = true)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0) return false;
        if (_groups.Any(group => string.Equals(group.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
            return false;
        var group = new BadgeGroup { Name = trimmed };
        if (includeSelection)
        {
            foreach (var entry in Items.Where(item => item.IsSelected))
                group.BadgeIds.Add(entry.Id);
        }
        _groups.Add(group);
        SaveGroups();
        RefreshGroupLabels();
        ReloadGroupChoices(includeSelection ? group.Id : SelectedGroup?.Id);
        return true;
    }

    public IReadOnlyList<(string Id, string Name, int Count)> ListGroups()
        => _groups
            .Select(group => (group.Id, group.Name, group.BadgeIds.Count(id => Items.Any(entry => entry.Id == id))))
            .ToList();

    public bool RenameGroup(string id, string name)
    {
        var group = _groups.FirstOrDefault(item => item.Id == id);
        var trimmed = name.Trim();
        if (group is null || trimmed.Length == 0) return false;
        if (_groups.Any(item => item.Id != id && string.Equals(item.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
            return false;
        group.Name = trimmed;
        SaveGroups();
        RefreshGroupLabels();
        ReloadGroupChoices(SelectedGroup?.Id);
        return true;
    }

    public void DeleteGroup(string id)
    {
        _groups.RemoveAll(group => group.Id == id);
        SaveGroups();
        RefreshGroupLabels();
        ReloadGroupChoices(SelectedGroup?.Id);
    }

    public IReadOnlyList<(string Id, string Name, bool Checked)> GroupMembershipOptions()
    {
        var selected = Items.Where(item => item.IsSelected).Select(item => item.Id).ToList();
        return _groups
            .Select(group => (group.Id, group.Name, selected.Count > 0 && selected.All(group.BadgeIds.Contains)))
            .ToList();
    }

    public void SetSelectionGroups(IReadOnlyCollection<string> groupIds)
    {
        var selected = Items.Where(item => item.IsSelected).Select(item => item.Id).ToHashSet();
        if (selected.Count == 0) return;
        var chosen = groupIds.ToHashSet();
        foreach (var group in _groups)
        {
            if (chosen.Contains(group.Id))
            {
                foreach (var id in selected)
                {
                    if (!group.BadgeIds.Contains(id))
                        group.BadgeIds.Add(id);
                }
            }
            else
            {
                group.BadgeIds.RemoveAll(selected.Contains);
            }
        }
        SaveGroups();
        RefreshGroupLabels();
        ListPageView.Refresh();
    }

    private void RefreshGroupLabels()
    {
        foreach (var entry in Items)
        {
            entry.GroupText = string.Join("、", _groups.Where(group => group.BadgeIds.Contains(entry.Id)).Select(group => group.Name));
        }
    }

    private void RemoveSelectionFromGroup()
    {
        var group = ActiveGroup();
        if (group is null) return;
        group.BadgeIds.RemoveAll(id => Items.Any(item => item.IsSelected && item.Id == id));
        SaveGroups();
        RefreshGroupLabels();
        ListPageView.Refresh();
    }

    private BadgeGroup? ActiveGroup()
        => string.IsNullOrEmpty(SelectedGroup?.Id) ? null : _groups.FirstOrDefault(group => group.Id == SelectedGroup.Id);

    private async Task UseSelectedAsync()
        => await UseSequenceAsync(ListPageView.Cast<BadgeEntry>().Where(entry => entry.IsSelected).ToList());

    private async Task UseGroupAsync()
    {
        var group = ActiveGroup();
        if (group is null) return;
        var entries = group.BadgeIds
            .Select(id => Items.FirstOrDefault(entry => entry.Id == id))
            .OfType<BadgeEntry>()
            .ToList();
        await UseSequenceAsync(entries);
    }

    private async Task UseSequenceAsync(IReadOnlyList<BadgeEntry> entries)
    {
        if (entries.Count == 0 || _batchUsing) return;
        IsBatchUsing = true;
        try
        {
            for (var index = 0; index < entries.Count; index++)
            {
                await InjectAsync(entries[index]);
                if (index < entries.Count - 1)
                    await Task.Delay(TimeSpan.FromMilliseconds(1500));
            }
        }
        finally
        {
            IsBatchUsing = false;
        }
    }

    private void ReloadGroupChoices(string? selectId = null)
    {
        var selected = selectId ?? SelectedGroup?.Id ?? string.Empty;
        GroupChoices.Clear();
        GroupChoices.Add(new GroupChoice("", "全部"));
        foreach (var group in _groups)
            GroupChoices.Add(new GroupChoice(group.Id, group.Name));
        SelectedGroup = GroupChoices.FirstOrDefault(choice => choice.Id == selected) ?? GroupChoices[0];
    }

    private void SaveGroups() => new BadgeGroupStore().Save(_groups);

    private void RaiseBatchCommands()
    {
        (AddSelectionToGroupCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (RemoveSelectionFromGroupCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (UseSelectedCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        (UseGroupCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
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

public sealed record GroupChoice(string Id, string Name);

public sealed class BadgeRevisionRow
{
    public required BadgeRevision Revision { get; init; }
    public required string WhenText { get; init; }
    public required string Summary { get; init; }
    public bool CanRestore { get; init; }
}
