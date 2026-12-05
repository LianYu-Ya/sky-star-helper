using System.IO;
using System.Text.Json;

namespace SkyBadge.Services;

public sealed class ConfigService
{
    private readonly object _lock = new();
    private JsonElement _root = JsonDocument.Parse("{}").RootElement;
    private (long mtime, long size)? _stamp;
    private DateTime _lastCheck = DateTime.MinValue;
    private static readonly TimeSpan CacheTime = TimeSpan.FromMilliseconds(500);

    public string GetString(string section, string key, string fallback)
    {
        var node = Section(section);
        if (node is { ValueKind: JsonValueKind.Object }
            && node.Value.TryGetProperty(key, out var value)
            && value.ValueKind == JsonValueKind.String)
            return value.GetString() ?? fallback;
        return fallback;
    }

    public double GetDouble(string section, string key, double fallback)
    {
        var node = Section(section);
        if (node is { ValueKind: JsonValueKind.Object }
            && node.Value.TryGetProperty(key, out var value))
        {
            if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number))
                return number;
            if (value.ValueKind == JsonValueKind.String
                && double.TryParse(value.GetString(), out number))
                return number;
        }
        return fallback;
    }

    public int GetInt(string section, string key, int fallback)
        => (int)GetDouble(section, key, fallback);

    public void Invalidate()
    {
        lock (_lock)
        {
            _stamp = null;
            _lastCheck = DateTime.MinValue;
            using var document = JsonDocument.Parse("{}");
            _root = document.RootElement.Clone();
        }
    }

    private JsonElement? Section(string section)
    {
        var root = Root();
        return root.TryGetProperty(section, out var node) ? node : null;
    }

    private JsonElement Root()
    {
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            if (now - _lastCheck < CacheTime) return _root;
            _lastCheck = now;

            var path = AppPaths.ConfigPath;
            if (!File.Exists(path)) return _root;
            var stamp = AppPaths.Signature(path);
            if (stamp != _stamp)
            {
                try
                {
                    var text = File.ReadAllText(path);
                    using var document = JsonDocument.Parse(text);
                    _root = document.RootElement.Clone();
                    _stamp = stamp;
                }
                catch
                {
                    // 配置损坏时继续使用上一份可用配置
                }
            }
            return _root;
        }
    }
}
