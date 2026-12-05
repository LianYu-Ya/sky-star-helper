using SkyBadge.Models;

namespace SkyBadge.Services;

public sealed class Logger
{
    private readonly object _lock = new();
    private readonly List<LogEntry> _recent = new();

    public event EventHandler<LogEntry>? EntryAdded;

    public void Log(string text, LogKind? kind = null)
    {
        var entry = new LogEntry(DateTime.Now.ToString("HH:mm:ss"), text,
            kind ?? Classify(text));
        lock (_lock)
        {
            _recent.Add(entry);
            if (_recent.Count > 600) _recent.RemoveRange(0, 100);
        }
        EntryAdded?.Invoke(this, entry);
    }

    public static LogKind Classify(string text)
    {
        var value = text.TrimStart();
        if (value.StartsWith("✓", StringComparison.Ordinal)) return LogKind.Success;
        if (value.StartsWith("×", StringComparison.Ordinal)
            || value.StartsWith("✗", StringComparison.Ordinal)
            || value.StartsWith("Traceback", StringComparison.Ordinal))
            return LogKind.Error;
        if (value.StartsWith("!", StringComparison.Ordinal) || value.StartsWith("WARN", StringComparison.Ordinal))
            return LogKind.Warning;
        if (value.Contains("[log]", StringComparison.Ordinal)) return LogKind.Dim;
        return LogKind.Info;
    }

    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_lock) return _recent.ToList();
    }
}
