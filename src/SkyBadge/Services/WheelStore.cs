using System.Globalization;
using System.IO;

namespace SkyBadge.Services;

public static class WheelStore
{
    public const string HotkeyId = "sky-wheel";
    public const int MinSlots = 2;
    public const int MaxSlots = 12;

    private static readonly string[] Slots = new string[MaxSlots];

    public static int SlotCount { get; private set; } = 8;

    public static double RotationDegrees { get; private set; }

    public static double RotationRadians => RotationDegrees * Math.PI / 180;

    public static string Hotkey { get; private set; } = string.Empty;

    public static event Action? Changed;

    public static IReadOnlyList<string> SlotIds => Slots;

    private static bool _loaded;

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        Load();
    }

    public static void Load()
    {
        Array.Clear(Slots);
        Hotkey = string.Empty;
        SlotCount = 8;
        RotationDegrees = 0;
        try
        {
            if (!File.Exists(AppPaths.WheelPath)) return;
            var lines = File.ReadAllLines(AppPaths.WheelPath);
            if (lines.Length > 0) Hotkey = lines[0].Trim();
            var slotStart = 1;
            if (lines.Length > 1 && lines[1].StartsWith("count:", StringComparison.Ordinal))
            {
                foreach (var part in lines[1].Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (part.StartsWith("count:", StringComparison.Ordinal)
                        && int.TryParse(part.AsSpan("count:".Length), out var count))
                        SlotCount = Math.Clamp(count, MinSlots, MaxSlots);
                    if (part.StartsWith("rotate:", StringComparison.Ordinal)
                        && double.TryParse(part.AsSpan("rotate:".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out var degrees))
                        RotationDegrees = Math.Clamp(degrees, -180, 180);
                }

                slotStart = 2;
            }

            for (var i = 0; i < MaxSlots && slotStart + i < lines.Length; i++)
                Slots[i] = lines[slotStart + i].Trim();
        }
        catch
        {
            Array.Clear(Slots);
            Hotkey = string.Empty;
            SlotCount = 8;
            RotationDegrees = 0;
        }
    }

    public static void SetRotation(double degrees)
    {
        _loaded = true;
        degrees = Math.Clamp(Math.Round(degrees), -180, 180);
        if (Math.Abs(degrees - RotationDegrees) < 0.001) return;
        RotationDegrees = degrees;
        Save();
        Changed?.Invoke();
    }

    public static void SetSlotCount(int count)
    {
        _loaded = true;
        count = Math.Clamp(count, MinSlots, MaxSlots);
        if (count == SlotCount) return;
        SlotCount = count;
        Save();
        Changed?.Invoke();
    }

    public static void SetSlot(int index, string? badgeId)
    {
        _loaded = true;
        if (index < 0 || index >= SlotCount) return;
        Slots[index] = badgeId?.Trim() ?? string.Empty;
        Save();
        Changed?.Invoke();
    }

    public static void SetHotkey(string? hotkey)
    {
        _loaded = true;
        Hotkey = hotkey?.Trim() ?? string.Empty;
        Save();
        Changed?.Invoke();
    }

    public static void Rebind()
    {
        if (string.IsNullOrWhiteSpace(Hotkey))
        {
            AppServices.Hotkeys.Release(HotkeyId);
            return;
        }

        AppServices.Hotkeys.TryBind(HotkeyId, Hotkey, out _);
    }

    private static void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(AppPaths.WheelPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var lines = new string[MaxSlots + 2];
            lines[0] = Hotkey;
            lines[1] = string.Create(CultureInfo.InvariantCulture, $"count:{SlotCount} rotate:{RotationDegrees:0}");
            for (var i = 0; i < MaxSlots; i++)
                lines[i + 2] = Slots[i] ?? string.Empty;
            File.WriteAllLines(AppPaths.WheelPath, lines);
        }
        catch
        {
        }
    }
}
