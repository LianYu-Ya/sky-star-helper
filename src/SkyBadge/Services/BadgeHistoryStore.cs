using System.IO;
using System.Text.Json;

namespace SkyBadge.Services;

public sealed class BadgeRevision
{
    public string BadgeId { get; set; } = string.Empty;
    public DateTime SavedAt { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? IconKey { get; set; }
    public int? CooldownSeconds { get; set; }
    public int? DurationSeconds { get; set; }
    public string? Hotkey { get; set; }
}

/// <summary>
/// 每个徽章保存过的旧版本。恢复时把当前内容也留在这里。
/// </summary>
public sealed class BadgeHistoryStore
{
    private const int MaxPerBadge = 100;
    private readonly object _lock = new();
    private Dictionary<string, List<BadgeRevision>> _items = new(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public BadgeHistoryStore() => Reload();

    public IReadOnlyList<BadgeRevision> For(string badgeId)
    {
        lock (_lock)
            return _items.TryGetValue(badgeId, out var list) ? list.ToList() : [];
    }

    public void Push(BadgeRevision revision)
    {
        if (string.IsNullOrWhiteSpace(revision.BadgeId)) return;
        lock (_lock)
        {
            if (!_items.TryGetValue(revision.BadgeId, out var list))
            {
                list = [];
                _items[revision.BadgeId] = list;
            }
            list.Insert(0, revision);
            if (list.Count > MaxPerBadge)
                list.RemoveRange(MaxPerBadge, list.Count - MaxPerBadge);
            Save();
        }
    }

    public void Reload()
    {
        lock (_lock)
        {
            _items = new Dictionary<string, List<BadgeRevision>>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(Path)) return;
                var raw = File.ReadAllText(Path);
                var loaded = JsonSerializer.Deserialize<Dictionary<string, List<BadgeRevision>>>(BadgeCipher.Open(raw), JsonOptions);
                if (loaded is null) return;
                foreach (var pair in loaded)
                {
                    if (!Guid.TryParse(pair.Key, out var parsed) || pair.Value is null) continue;
                    var list = pair.Value
                        .Where(item => !string.IsNullOrWhiteSpace(item.Name) && !string.IsNullOrWhiteSpace(item.Url))
                        .ToList();
                    if (list.Count == 0) continue;
                    _items[parsed.ToString("D")] = list;
                }
                if (!BadgeCipher.IsProtected(raw)) Save();
            }
            catch (Exception)
            {
            }
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.UserDataDir);
            File.WriteAllText(Path, BadgeCipher.Protect(JsonSerializer.Serialize(_items, JsonOptions)));
        }
        catch (Exception)
        {
        }
    }

    private static string Path => System.IO.Path.Combine(AppPaths.UserDataDir, "badge-history.json");
}
