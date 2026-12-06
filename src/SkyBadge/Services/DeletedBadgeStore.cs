using System.IO;
using System.Text.Json;

namespace SkyBadge.Services;

public sealed class DeletedBadge
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? IconKey { get; set; }
    public int UseCount { get; set; }
    public int? CooldownSeconds { get; set; }
    public int? DurationSeconds { get; set; }
    public string? Hotkey { get; set; }
    public DateTime AddedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public DateTime DeletedAt { get; set; }

    public string WhenText => DeletedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
}

/// <summary>
/// 最近删除。徽章从列表移出后留在这里，可以恢复。
/// </summary>
public sealed class DeletedBadgeStore
{
    private readonly object _lock = new();
    private readonly List<DeletedBadge> _items = new();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public DeletedBadgeStore() => Reload();

    public IReadOnlyList<DeletedBadge> Snapshot()
    {
        lock (_lock) return _items.ToList();
    }

    public void Add(DeletedBadge item)
    {
        lock (_lock)
        {
            _items.Insert(0, item);
            Save();
        }
    }

    public void Remove(DeletedBadge item)
    {
        lock (_lock)
        {
            if (!_items.Remove(item)) return;
            Save();
        }
    }

    public void Reload()
    {
        lock (_lock)
        {
            _items.Clear();
            try
            {
                if (!File.Exists(Path)) return;
                var raw = File.ReadAllText(Path);
                var loaded = JsonSerializer.Deserialize<List<DeletedBadge>>(BadgeCipher.Open(raw), JsonOptions);
                if (loaded is null) return;
                foreach (var item in loaded)
                {
                    if (string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Url)) continue;
                    if (!Guid.TryParse(item.Id, out var parsed)) continue;
                    item.Id = parsed.ToString("D");
                    _items.Add(item);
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

    private static string Path => System.IO.Path.Combine(AppPaths.UserDataDir, "recent-deleted.json");
}
