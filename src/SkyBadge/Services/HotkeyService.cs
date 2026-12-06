using System.Runtime.InteropServices;

namespace SkyBadge.Services;

public sealed class HotkeyService
{
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private IntPtr _window;
    private int _nextId = 1;
    private readonly Dictionary<int, string> _badgeById = new();
    private readonly Dictionary<string, (int Id, HotkeyGesture Gesture)> _byBadge = new(StringComparer.Ordinal);

    public event Action<string>? Pressed;
    public event Action? Attached;

    public bool IsAttached => _window != IntPtr.Zero;

    public void Attach(IntPtr window)
    {
        _window = window;
        Attached?.Invoke();
    }

    public void HandleMessage(int message, IntPtr wParam)
    {
        if (message != WmHotkey) return;
        if (_badgeById.TryGetValue(wParam.ToInt32(), out var badgeId))
            Pressed?.Invoke(badgeId);
    }

    public string? OtherProgramConflict(string? badgeId, string gestureText)
    {
        if (_window == IntPtr.Zero) return "窗口还没准备好，稍后再设快捷键。";
        if (!HotkeyGesture.TryParse(gestureText, out var gesture, out var error)) return error;
        if (badgeId is not null
            && _byBadge.TryGetValue(badgeId, out var owned)
            && owned.Gesture.Modifiers == gesture.Modifiers
            && owned.Gesture.Key == gesture.Key)
            return null;

        const int probeId = 0x5B0D;
        if (RegisterHotKey(_window, probeId, gesture.NativeModifiers | ModNoRepeat, gesture.VirtualKey))
        {
            UnregisterHotKey(_window, probeId);
            return null;
        }

        return $"快捷键 {gesture.Text} 已被其他程序占用。";
    }

    public bool TryBind(string badgeId, string? gestureText, out string? error)
    {
        error = null;
        Release(badgeId);
        if (string.IsNullOrWhiteSpace(gestureText)) return true;
        if (!HotkeyGesture.TryParse(gestureText, out var gesture, out error)) return false;
        if (_window == IntPtr.Zero)
        {
            error = "窗口还没准备好，稍后再设快捷键。";
            return false;
        }

        var id = _nextId++;
        if (!RegisterHotKey(_window, id, gesture.NativeModifiers | ModNoRepeat, gesture.VirtualKey))
        {
            error = $"快捷键 {gesture.Text} 已被其他程序占用。";
            return false;
        }

        _badgeById[id] = badgeId;
        _byBadge[badgeId] = (id, gesture);
        return true;
    }

    public void Release(string badgeId)
    {
        if (!_byBadge.Remove(badgeId, out var owned)) return;
        UnregisterHotKey(_window, owned.Id);
        _badgeById.Remove(owned.Id);
    }

    public void Dispose()
    {
        foreach (var owned in _byBadge.Values)
            UnregisterHotKey(_window, owned.Id);
        _byBadge.Clear();
        _badgeById.Clear();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
