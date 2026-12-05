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
    private DateTime? _durationUntil;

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
            OnPropertyChanged(nameof(UseCountText));
        }
    }

    public string UseCountText => $"使用次数 {_useCount + (AppServices.Debug.Enabled ? _debugUses : 0)}";

    public void AddDebugUse()
    {
        _debugUses++;
        OnPropertyChanged(nameof(UseCountText));
    }

    public void ClearDebugUses()
    {
        if (_debugUses == 0) return;
        _debugUses = 0;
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

    public bool TimingKnown { get; set; }
    public string? Hotkey { get; set; }

    public int? CooldownSeconds
    {
        get => _cooldownSeconds;
        set
        {
            if (!SetProperty(ref _cooldownSeconds, value)) return;
            OnPropertyChanged(nameof(TimingText));
            OnPropertyChanged(nameof(HasTimingText));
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

    public string UseButtonText => IsCooling ? "冷却中" : "使用";

    public string? CooldownTip
    {
        get
        {
            if (_cooldownUntil is not DateTime until || until <= DateTime.Now) return null;
            var left = Math.Max(1, (int)Math.Ceiling((until - DateTime.Now).TotalSeconds));
            return $"剩余 {FormatRemain(left)}，可以直接再次点击使用";
        }
    }

    public string? DurationTip
    {
        get
        {
            if (_durationSeconds is not int total || total <= 0 || _durationUntil is not DateTime until || until <= DateTime.Now) return null;
            var left = Math.Max(1, (int)Math.Ceiling((until - DateTime.Now).TotalSeconds));
            return "剩余 " + FormatRemain(left);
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

    public void StartCycle()
    {
        var now = DateTime.Now;
        _cooldownUntil = _cooldownSeconds is int cooldown && cooldown > 0 ? now.AddSeconds(cooldown) : null;
        _durationUntil = _durationSeconds is int duration && duration > 0 ? now.AddSeconds(duration) : null;
        RaiseLive();
    }

    public bool Tick()
    {
        var now = DateTime.Now;
        var wasLive = IsCooling || DurationRunning;
        if (_cooldownUntil is DateTime cooldown && now >= cooldown) _cooldownUntil = null;
        if (_durationUntil is DateTime duration && now >= duration) _durationUntil = null;
        var alive = IsCooling || DurationRunning;
        if (wasLive || alive) RaiseLive();
        return alive;
    }

    private void RaiseLive()
    {
        OnPropertyChanged(nameof(UseButtonText));
        OnPropertyChanged(nameof(CooldownTip));
        OnPropertyChanged(nameof(DurationTip));
        OnPropertyChanged(nameof(IsCooling));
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
