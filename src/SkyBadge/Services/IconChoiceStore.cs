using System.IO;
using System.Text.Json;

namespace SkyBadge.Services;

/// <summary>
/// 用户为某条徽章指定的图标。没有记录时按链接里的 SKU 自动选图。
/// </summary>
public sealed class IconChoiceStore
{
    private readonly object _lock = new();
    private Dictionary<string, string> _choices = new(StringComparer.Ordinal);

    public IconChoiceStore() => Reload();

    public string? Get(string url)
    {
        lock (_lock)
            return _choices.TryGetValue(url, out var value) ? value : null;
    }

    public void Set(string url, string? key)
    {
        lock (_lock)
        {
            if (string.IsNullOrWhiteSpace(key)) _choices.Remove(url);
            else _choices[url] = key;
            Save();
        }
    }

    public void Move(string from, string to)
    {
        if (string.Equals(from, to, StringComparison.Ordinal)) return;
        lock (_lock)
        {
            if (!_choices.TryGetValue(from, out var value)) return;
            _choices.Remove(from);
            _choices[to] = value;
            Save();
        }
    }

    public void Remove(string url)
    {
        lock (_lock)
        {
            if (!_choices.Remove(url)) return;
            Save();
        }
    }

    public void Reload()
    {
        lock (_lock)
        {
            _choices = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(Path)) return;
                var raw = File.ReadAllText(Path);
                var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(BadgeCipher.Open(raw));
                if (loaded is null) return;
                foreach (var pair in loaded)
                    if (!string.IsNullOrWhiteSpace(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value))
                        _choices[pair.Key] = pair.Value;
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
            File.WriteAllText(Path, BadgeCipher.Protect(JsonSerializer.Serialize(_choices)));
        }
        catch (Exception)
        {
        }
    }

    private static string Path => System.IO.Path.Combine(AppPaths.UserDataDir, "icon-choices.json");
}
