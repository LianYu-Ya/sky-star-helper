using System.Windows.Media;
using SkyBadge.Infrastructure;
using SkyBadge.Services;
using Wpf.Ui.Controls;

namespace SkyBadge.Models;

public sealed class BadgeEntry : ObservableObject
{
    private string _name;
    private string _url;
    private int _useCount;
    private int _debugUses;
    private ImageSource? _icon;
    private int? _cooldownSeconds;
    private int? _durationSeconds;
    private DateTime? _cooldownUntil;
    private DateTime? _firstCooldownUntil;
    private DateTime? _durationUntil;
    private DateTime? _firstDurationUntil;

    public BadgeEntry(string name, string url, string? id = null)
    {
        _name = name;
        _url = url;
        if (Guid.TryParse(id, out var parsed))
        {
            Id = parsed.ToString("D");
        }
        else
        {
            Id = Guid.NewGuid().ToString("D");
            IdGenerated = true;
        }
    }

    public string Id { get; }
    public bool IdGenerated { get; }
    public DateTime AddedAt { get; set; }
    public bool AddedKnown { get; set; }
    public DateTime? ModifiedAt { get; set; }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string Url
    {
        get => _url;
        set => SetProperty(ref _url, value);
    }

    public int UseCount
    {
        get => _useCount;
        set
        {
            if (!SetProperty(ref _useCount, value)) return;
            OnPropertyChanged(nameof(ShownUseCount));
            OnPropertyChanged(nameof(UseCountText));
        }
    }

    public int ShownUseCount => _useCount + (AppServices.Debug.Enabled ? _debugUses : 0);

    public string UseCountText => $"使用次数 {ShownUseCount}";

    private string _groupText = string.Empty;

    public string GroupText
    {
        get => _groupText;
        set
        {
            if (!SetProperty(ref _groupText, value)) return;
            OnPropertyChanged(nameof(HasGroupText));
        }
    }

    public bool HasGroupText => _groupText.Length > 0;

    public void AddDebugUse()
    {
        _debugUses++;
        OnPropertyChanged(nameof(ShownUseCount));
        OnPropertyChanged(nameof(UseCountText));
    }

    public void ClearDebugUses()
    {
        if (_debugUses == 0) return;
        _debugUses = 0;
        OnPropertyChanged(nameof(ShownUseCount));
        OnPropertyChanged(nameof(UseCountText));
    }
    public string Description => LinksService.Describe(this);

    public ImageSource? Icon
    {
        get => _icon;
        set
        {
            if (!SetProperty(ref _icon, value)) return;
            OnPropertyChanged(nameof(HasIcon));
        }
    }

    public bool HasIcon => _icon is not null;

    private bool _isSelected;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (!SetProperty(ref _isSelected, value)) return;
            SelectionChanged?.Invoke(this);
        }
    }

    public event Action<BadgeEntry>? SelectionChanged;

    public bool TimingKnown { get; set; }

    private string? _hotkey;
    private string? _hotkeyWarning;

    public string? Hotkey
    {
        get => _hotkey;
        set
        {
            if (!SetProperty(ref _hotkey, value)) return;
            OnPropertyChanged(nameof(HasHotkey));
        }
    }

    public bool HasHotkey => !string.IsNullOrWhiteSpace(_hotkey);

    public string? HotkeyWarning
    {
        get => _hotkeyWarning;
        set
        {
            if (!SetProperty(ref _hotkeyWarning, value)) return;
            OnPropertyChanged(nameof(HasHotkeyWarning));
        }
    }

    public bool HasHotkeyWarning => !string.IsNullOrWhiteSpace(_hotkeyWarning);

    private bool _isDragging;

    public bool IsDragging
    {
        get => _isDragging;
        set => SetProperty(ref _isDragging, value);
    }

    public int? CooldownSeconds
    {
        get => _cooldownSeconds;
        set
        {
            if (!SetProperty(ref _cooldownSeconds, value)) return;
            OnPropertyChanged(nameof(TimingText));
            OnPropertyChanged(nameof(HasTimingText));
            OnPropertyChanged(nameof(CooldownLine));
            OnPropertyChanged(nameof(HasCooldownLine));
        }
    }

    public int? DurationSeconds
    {
        get => _durationSeconds;
        set
        {
            if (!SetProperty(ref _durationSeconds, value)) return;
            OnPropertyChanged(nameof(TimingText));
            OnPropertyChanged(nameof(HasTimingText));
            OnPropertyChanged(nameof(DurationLine));
            OnPropertyChanged(nameof(HasDurationLine));
        }
    }

    public string TimingText
    {
        get
        {
            var parts = new List<string>();
            if (_durationSeconds is int duration)
                parts.Add("持续 " + FormatClock(duration));
            if (_cooldownSeconds is int cooldown)
                parts.Add(cooldown == 0 ? "无冷却" : "冷却 " + FormatClock(cooldown));
            return string.Join("  ", parts);
        }
    }

    public bool HasTimingText => TimingText.Length > 0;

    public string DurationLine => _durationSeconds is int duration ? "持续 " + FormatClock(duration) : string.Empty;

    public bool HasDurationLine => DurationLine.Length > 0;

    public string CooldownLine => _cooldownSeconds is int cooldown
        ? cooldown == 0 ? "无冷却" : "冷却 " + FormatClock(cooldown)
        : string.Empty;

    public bool HasCooldownLine => CooldownLine.Length > 0;

    public string AddedText
    {
        get
        {
            if (!AddedKnown || AddedAt == default) return string.Empty;
            return "添加于 " + FormatStamp(AddedAt);
        }
    }

    public string ModifiedText => ModifiedAt is DateTime at && at != default
        ? "上一次修改 " + FormatStamp(at)
        : "尚未修改";

    private static string FormatStamp(DateTime at)
    {
        var local = at.Kind == DateTimeKind.Utc ? at.ToLocalTime() : at;
        return local.ToString("yyyy/M/d HH:mm");
    }

    public string UseButtonText => IsCooling ? "冷却中" : "使用";

    private int _usePulse;
    private bool _cyclePending;
    public int UsePulse => _usePulse;

    public bool Celebrating { get; private set; }

    public bool ShowCoolingChrome => IsCooling && !Celebrating;

    private bool _paintSecondary;

    public bool PaintSecondary => _paintSecondary || ShowCoolingChrome;

    public void SetPaintSecondary(bool value)
    {
        if (_paintSecondary == value) return;
        _paintSecondary = value;
        OnPropertyChanged(nameof(PaintSecondary));
    }

    public void EndCelebrate()
    {
        if (!Celebrating) return;
        Celebrating = false;
        if (_cyclePending)
        {
            _cyclePending = false;
            var now = DateTime.Now;
            _cooldownUntil = _cooldownSeconds is int cooldown && cooldown > 0 ? now.AddSeconds(cooldown) : null;
            if (_firstCooldownUntil is not DateTime firstCooldown || firstCooldown <= now)
                _firstCooldownUntil = _cooldownUntil;
            _durationUntil = _durationSeconds is int duration && duration > 0 ? now.AddSeconds(duration) : null;
            if (_firstDurationUntil is not DateTime firstDuration || firstDuration <= now)
                _firstDurationUntil = _durationUntil;
        }
        OnPropertyChanged(nameof(Celebrating));
        OnPropertyChanged(nameof(ShowCoolingChrome));
        OnPropertyChanged(nameof(UseButtonText));
        RaiseLive();
    }

    public string? CooldownTip
    {
        get
        {
            if (_cooldownUntil is not DateTime current || current <= DateTime.Now) return null;
            var currentLeft = Math.Max(1, (int)Math.Ceiling((current - DateTime.Now).TotalSeconds));
            var firstText = _firstCooldownUntil is not DateTime first || first <= DateTime.Now
                ? "第一次触发的冷却已结束"
                : $"第一次触发后还剩 {FormatRemain(Math.Max(1, (int)Math.Ceiling((first - DateTime.Now).TotalSeconds)))}";
            return $"当前还剩 {FormatRemain(currentLeft)}，可以直接再次点击使用\n{firstText}";
        }
    }

    public string? DurationTip
    {
        get
        {
            if (_durationUntil is not DateTime current || current <= DateTime.Now) return null;
            var currentLeft = Math.Max(1, (int)Math.Ceiling((current - DateTime.Now).TotalSeconds));
            var firstText = _firstDurationUntil is not DateTime first || first <= DateTime.Now
                ? "第一次触发的持续已结束"
                : $"第一次触发后还剩 {FormatRemain(Math.Max(1, (int)Math.Ceiling((first - DateTime.Now).TotalSeconds)))}";
            return $"当前还剩 {FormatRemain(currentLeft)}\n{firstText}";
        }
    }

    public bool IsCooling => _cooldownUntil is DateTime until && until > DateTime.Now;

    public double CooldownRatio
    {
        get
        {
            if (_cooldownSeconds is not int total || total <= 0 || _cooldownUntil is not DateTime until) return 0;
            var left = (until - DateTime.Now).TotalSeconds;
            if (left <= 0) return 0;
            return Math.Clamp(1 - left / total, 0, 1);
        }
    }

    private bool DurationRunning => _durationUntil is DateTime until && until > DateTime.Now;

    public bool ShowDurationBar
        => _durationSeconds is int total && total > 0 && DurationRunning;

    public double DurationRatio
    {
        get
        {
            if (_durationSeconds is not int total || total <= 0 || _durationUntil is not DateTime until) return 0;
            var left = (until - DateTime.Now).TotalSeconds;
            if (left <= 0) return 0;
            return Math.Clamp(left / total, 0, 1);
        }
    }

    public double DurationDownRatio => ShowDurationBar ? 1 - DurationRatio : 0;

    private int _autoMode;
    private int _autoEverySeconds = 5;
    private bool _autoRunning;
    private bool _autoRetreat;
    private bool _autoGap;
    private bool _autoArmed;
    private DateTime _autoWaitStart;
    private DateTime _autoDue;
    private DateTime _autoRetreatStart;
    private DateTime _autoGapUntil;
    private TimeSpan? _autoPausedRemain;
    private double _autoRatio;

    public int AutoMode
    {
        get => _autoMode;
        set
        {
            if (!SetProperty(ref _autoMode, value)) return;
            if (_autoRunning && !_autoRetreat) BeginAutoWait(DateTime.Now);
        }
    }

    public int AutoEverySeconds
    {
        get => _autoEverySeconds;
        set
        {
            if (value < 1) value = 1;
            if (value > 86400) value = 86400;
            if (!SetProperty(ref _autoEverySeconds, value)) return;
            if (_autoRunning && _autoMode == 1 && !_autoRetreat) BeginAutoWait(DateTime.Now);
        }
    }

    public bool AutoRunning
    {
        get => _autoRunning;
        private set => SetProperty(ref _autoRunning, value);
    }

    public double AutoRatio => _autoRatio;

    public double SampleAutoRatio(DateTime now)
    {
        if (!_autoRunning) return 0;
        if (_autoRetreat)
        {
            var t = (now - _autoRetreatStart).TotalMilliseconds / 280d;
            if (t >= 1) return 0;
            var eased = 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
            return 1 - eased;
        }

        if (_autoGap) return 0;
        var span = (_autoDue - _autoWaitStart).TotalSeconds;
        if (span < 0.05) span = 0.05;
        if (now >= _autoDue) return 1;
        return Math.Clamp((now - _autoWaitStart).TotalSeconds / span, 0, 1);
    }

    public bool CanAuto(out string reason)
    {
        if (_autoMode == 0 && (_cooldownSeconds is not int seconds || seconds <= 0))
        {
            reason = "这个徽章没有冷却";
            return false;
        }

        if (_autoMode == 1 && _autoEverySeconds < 1)
        {
            reason = "先填写时间";
            return false;
        }

        reason = "";
        return true;
    }

    public void StopAuto()
    {
        if (!_autoRunning) return;
        AutoRunning = false;
    }

    public void ToggleAuto()
    {
        if (_autoRunning)
        {
            var now = DateTime.Now;
            if (_autoGap)
                _autoPausedRemain = _autoGapUntil > now ? _autoGapUntil - now : TimeSpan.Zero;
            else if (!_autoRetreat)
                _autoPausedRemain = _autoDue > now ? _autoDue - now : TimeSpan.Zero;
            AutoRunning = false;
            return;
        }

        if (!CanAuto(out _)) return;
        AutoRunning = true;
        if (_autoPausedRemain is TimeSpan leftRemain && _autoGap)
            _autoGapUntil = DateTime.Now + leftRemain;
        else if (_autoPausedRemain is TimeSpan leftWait && !_autoRetreat)
        {
            var span = AutoSpan();
            _autoDue = DateTime.Now + leftWait;
            _autoWaitStart = _autoDue - span;
            if (_autoWaitStart > DateTime.Now) _autoWaitStart = DateTime.Now;
        }
        else
        {
            _autoRetreat = false;
            _autoGap = false;
            _autoArmed = false;
            _autoWaitStart = DateTime.Now;
            _autoDue = DateTime.Now;
            SetAutoRatio(0);
        }
        _autoPausedRemain = null;
    }

    public bool TakeAutoFire(DateTime now)
    {
        if (!_autoRunning || _autoRetreat || _autoGap || _autoArmed || now < _autoDue) return false;
        _autoArmed = true;
        return true;
    }

    public void BeginAutoRetreat()
    {
        _autoArmed = false;
        _autoRetreat = true;
        _autoRetreatStart = DateTime.Now;
        SetAutoRatio(1);
    }

    public void DelayAuto(TimeSpan by)
    {
        _autoArmed = false;
        _autoRetreat = false;
        _autoGap = false;
        _autoWaitStart = DateTime.Now;
        _autoDue = DateTime.Now + by;
    }

    public void AdvanceAuto(DateTime now)
    {
        if (!_autoRunning) return;
        if (_autoRetreat)
        {
            var t = (now - _autoRetreatStart).TotalMilliseconds / 280d;
            if (t >= 1)
            {
                _autoRetreat = false;
                _autoGap = true;
                _autoGapUntil = now.AddMilliseconds(Random.Shared.Next(3000, 5001));
                SetAutoRatio(0);
                return;
            }
            var eased = 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
            SetAutoRatio(1 - eased);
            return;
        }

        if (_autoGap)
        {
            if (now >= _autoGapUntil)
            {
                _autoGap = false;
                BeginAutoWait(now);
            }
            else
            {
                SetAutoRatio(0);
            }
            return;
        }

        var span = (_autoDue - _autoWaitStart).TotalSeconds;
        if (span < 0.05) span = 0.05;
        var gone = (now - _autoWaitStart).TotalSeconds;
        SetAutoRatio(now >= _autoDue ? 1 : Math.Clamp(gone / span, 0, 1));
    }

    private void BeginAutoWait(DateTime now)
    {
        _autoRetreat = false;
        _autoGap = false;
        _autoArmed = false;
        _autoWaitStart = now;
        _autoDue = now + AutoSpan();
        SetAutoRatio(0);
    }

    private TimeSpan AutoSpan()
    {
        if (_autoMode == 0)
        {
            var total = _cooldownSeconds ?? 0;
            if (total <= 0) return TimeSpan.FromSeconds(1);
            return TimeSpan.FromSeconds(total);
        }
        return TimeSpan.FromSeconds(Math.Max(1, _autoEverySeconds));
    }

    private void SetAutoRatio(double value)
    {
        if (Math.Abs(_autoRatio - value) < 0.001 && value is not (0d or 1d)) return;
        _autoRatio = value;
        OnPropertyChanged(nameof(AutoRatio));
    }

    public void StartCycle()
    {
        if (Celebrating) return;
        _cyclePending = true;
        _usePulse++;
        Celebrating = true;
        OnPropertyChanged(nameof(UsePulse));
        OnPropertyChanged(nameof(Celebrating));
        OnPropertyChanged(nameof(ShowCoolingChrome));
        RaiseLive();
    }

    public bool Tick()
    {
        var now = DateTime.Now;
        var hadCooldown = _cooldownUntil.HasValue;
        var hadFirst = _firstCooldownUntil.HasValue;
        var hadDuration = _durationUntil.HasValue;
        var hadFirstDuration = _firstDurationUntil.HasValue;
        if (_cooldownUntil is DateTime cooldown && now >= cooldown) _cooldownUntil = null;
        if (_firstCooldownUntil is DateTime first && now >= first) _firstCooldownUntil = null;
        if (_durationUntil is DateTime duration && now >= duration) _durationUntil = null;
        if (_firstDurationUntil is DateTime firstDuration && now >= firstDuration) _firstDurationUntil = null;
        var alive = IsCooling || DurationRunning
            || _firstCooldownUntil is DateTime stillCooldown && stillCooldown > now
            || _firstDurationUntil is DateTime stillDuration && stillDuration > now;
        if (hadCooldown && !IsCooling) CoolingEnded = true;
        if (hadCooldown || hadFirst || hadDuration || hadFirstDuration || alive) RaiseLive();
        return alive;
    }

    public bool CoolingEnded { get; private set; }

    public bool TakeCoolingEnded()
    {
        if (!CoolingEnded) return false;
        CoolingEnded = false;
        return true;
    }

    public void RefreshCycle() => RaiseLive();

    private void RaiseLive()
    {
        OnPropertyChanged(nameof(IsCooling));
        OnPropertyChanged(nameof(ShowCoolingChrome));
        OnPropertyChanged(nameof(PaintSecondary));
        OnPropertyChanged(nameof(UseButtonText));
        OnPropertyChanged(nameof(CooldownTip));
        OnPropertyChanged(nameof(DurationTip));
        OnPropertyChanged(nameof(CooldownRatio));
        OnPropertyChanged(nameof(ShowDurationBar));
        OnPropertyChanged(nameof(DurationRatio));
        OnPropertyChanged(nameof(DurationDownRatio));
    }

    private static string FormatRemain(int totalSeconds)
    {
        if (totalSeconds < 60) return $"{totalSeconds}秒";
        return $"{totalSeconds / 60}分{totalSeconds % 60}秒";
    }

    private static string FormatClock(int totalSeconds)
    {
        if (totalSeconds < 0) totalSeconds = 0;
        var minutes = totalSeconds / 60;
        var seconds = totalSeconds % 60;
        return $"{minutes}分{seconds}秒";
    }
}

public enum LogKind
{
    Info,
    Success,
    Error,
    Warning,
    Dim,
}

public sealed record LogEntry(string TimeText, string Text, LogKind Kind);

public enum StatusTone
{
    Muted,
    Ok,
    Warn,
    Error,
}

public sealed record BadgeStatus(
    int Pid,
    bool ModuleLoaded,
    bool Connected,
    string? Ping,
    int? Ticks,
    bool Admin)
{
    public static readonly BadgeStatus Empty = new(0, false, false, null, null, false);

    public bool Running => Pid > 0;
    public bool AnchorBroken => Ping?.Contains("fn=0x0", StringComparison.Ordinal) == true;

    public string Summary => Pid switch
    {
        < 0 => "无法枚举进程",
        0 => "未检测到 Sky.exe",
        _ when Connected => $"已连接 · PID {Pid}",
        _ when ModuleLoaded => $"已注入 · 等待 Hook · PID {Pid}",
        _ => $"游戏在运行 · 未注入 · PID {Pid}",
    };

    public StatusTone Tone => Connected
        ? StatusTone.Ok
        : Pid == 0 ? StatusTone.Error : StatusTone.Warn;
}

public sealed record StatusRow(SymbolRegular Symbol, string Label, string Value, StatusTone Tone);

public sealed record PathItem(string Key, string Label, string Value, bool CanOpen);

public sealed record AppearanceSettings(string Theme = "Light", bool CloseToTray = true);
