using System.Windows.Input;

namespace SkyBadge.Services;

public readonly record struct HotkeyGesture(ModifierKeys Modifiers, Key Key)
{
    public bool HasRequiredModifier =>
        Modifiers.HasFlag(ModifierKeys.Control)
        || Modifiers.HasFlag(ModifierKeys.Alt)
        || Modifiers.HasFlag(ModifierKeys.Windows);

    public string Text => Format(Modifiers, Key);

    public uint NativeModifiers
    {
        get
        {
            uint value = 0;
            if (Modifiers.HasFlag(ModifierKeys.Alt)) value |= 0x0001;
            if (Modifiers.HasFlag(ModifierKeys.Control)) value |= 0x0002;
            if (Modifiers.HasFlag(ModifierKeys.Shift)) value |= 0x0004;
            if (Modifiers.HasFlag(ModifierKeys.Windows)) value |= 0x0008;
            return value;
        }
    }

    public uint VirtualKey => (uint)KeyInterop.VirtualKeyFromKey(Key);

    public static string Format(ModifierKeys modifiers, Key key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(KeyLabel(key));
        return string.Join("+", parts);
    }

    public static bool TryParse(string? text, out HotkeyGesture gesture, out string? error)
    {
        gesture = default;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "请按下快捷键。";
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            error = "快捷键必须以 Ctrl、Alt 或 Win 开头。";
            return false;
        }

        var modifiers = ModifierKeys.None;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            modifiers |= parts[i].ToLowerInvariant() switch
            {
                "ctrl" or "control" => ModifierKeys.Control,
                "alt" => ModifierKeys.Alt,
                "win" or "windows" => ModifierKeys.Windows,
                "shift" => ModifierKeys.Shift,
                _ => ModifierKeys.None,
            };
        }

        if (!Enum.TryParse<Key>(parts[^1], ignoreCase: true, out var key) || key == Key.None)
        {
            error = "无法识别这个按键。";
            return false;
        }

        gesture = new HotkeyGesture(modifiers, key);
        if (!gesture.HasRequiredModifier)
        {
            error = "快捷键必须以 Ctrl、Alt 或 Win 开头。";
            return false;
        }

        return true;
    }

    public static bool Same(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        if (!TryParse(left, out var a, out _) || !TryParse(right, out var b, out _))
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        return a.Modifiers == b.Modifiers && a.Key == b.Key;
    }

    private static string KeyLabel(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((int)(key - Key.D0)).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Num" + (int)(key - Key.NumPad0),
        _ => key.ToString(),
    };
}
