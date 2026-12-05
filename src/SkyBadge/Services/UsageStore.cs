using System.IO;
using System.Text.Json;

namespace SkyBadge.Services;

/// <summary>
/// 按徽章标识累计使用次数，保存在数据目录的 usage.json。
/// </summary>
public sealed class UsageStore
{
    private readonly object _lock = new();
    private Dictionary<string, int> _counts = new(StringComparer.Ordinal);

    public UsageStore() => Reload();

    public int Get(string url)
    {
        lock (_lock)
            return _counts.TryGetValue(url, out var count) ? count : 0;
    }

    public int Increment(string url)
    {
        lock (_lock)
        {
            var count = (_counts.TryGetValue(url, out var current) ? current : 0) + 1;
            _counts[url] = count;
            Save();
            return count;
        }
    }

    public void Move(string from, string to)
    {
        if (string.Equals(from, to, StringComparison.Ordinal)) return;
        lock (_lock)
        {
            if (!_counts.TryGetValue(from, out var count)) return;
            _counts.Remove(from);
            _counts[to] = count;
            Save();
        }
    }

    public void Set(string url, int count)
    {
        lock (_lock)
        {
            if (count <= 0) _counts.Remove(url);
            else _counts[url] = count;
            Save();
        }
    }

    public void Remove(string url)
    {
        lock (_lock)
        {
            if (!_counts.Remove(url)) return;
            Save();
        }
    }

    public void Reload()
    {
        lock (_lock)
        {
            _counts = new Dictionary<string, int>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(Path)) return;
                var loaded = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(Path));
                if (loaded is null) return;
                foreach (var pair in loaded)
                    if (!string.IsNullOrWhiteSpace(pair.Key) && pair.Value > 0)
                        _counts[pair.Key] = pair.Value;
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
            var json = JsonSerializer.Serialize(_counts);
            File.WriteAllText(Path, json);
        }
        catch (Exception)
        {
        }
    }

    private static string Path => System.IO.Path.Combine(AppPaths.UserDataDir, "usage.json");
}
