using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using SkyBadge.Models;

namespace SkyBadge.Services;

public sealed class LinkBook
{
    private readonly List<BadgeEntry> _entries = new();
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _byName = new(StringComparer.Ordinal);
    private readonly List<string> _lowerNames = new();

    public IReadOnlyList<BadgeEntry> Entries => _entries;
    public int Count => _entries.Count;
    public string? Path { get; set; }

    public void Add(BadgeEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Url) || !_seen.Add(entry.Url)) return;
        _byName.TryAdd(entry.Name, _entries.Count);
        _entries.Add(entry);
        _lowerNames.Add(entry.Name.ToLowerInvariant());
    }

    public BadgeEntry? Find(string query)
    {
        var q = (query ?? string.Empty).Trim();
        if (q.Length == 0) return null;
        if (int.TryParse(q, out var number))
            return number >= 1 && number <= _entries.Count ? _entries[number - 1] : null;
        if (_byName.TryGetValue(q, out var exact)) return _entries[exact];

        var low = q.ToLowerInvariant();
        var hits = new List<int>();
        for (var i = 0; i < _entries.Count; i++)
            if (_lowerNames[i].Contains(low, StringComparison.Ordinal))
                hits.Add(i);
        if (hits.Count == 1) return _entries[hits[0]];
        if (hits.Count > 1)
        {
            hits.Sort((a, b) => _entries[a].Url.Length.CompareTo(_entries[b].Url.Length));
            if (_entries[hits[0]].Url.Length < _entries[hits[1]].Url.Length)
                return _entries[hits[0]];
        }
        return null;
    }
}

public sealed class LinksService
{
    private const string DefaultFile = "badges.txt";
    public const string SkyHost = "sky.thatg.co";
    private const string Header =
        "# 光遇徽章助手 —— 徽章列表\n# 在程序界面里添加/删除即可，一般不需要手改这个文件\n\n";

    private static readonly string[] UrlPrefixes = ["http://", "https://"];
    private const string TrailingJunk = " \t\r\n，。；;、'\"“”‘’<>《》";
    private const string NameTrim = TrailingJunk + "-—–~:：";

    private static readonly Regex PairSplit = new(@"\s*[\t|｜]\s*", RegexOptions.Compiled);
    private static readonly Regex UidRegex = new("[?&]u=([0-9a-fA-F]+)", RegexOptions.Compiled);
    private static readonly Regex TagRegex = new("[?&]c=([0-9a-fA-F]+)", RegexOptions.Compiled);

    private readonly object _lock = new();
    private readonly Dictionary<string, ((long mtime, long size) stamp, LinkBook book)> _cache = new();

    public (LinkBook book, string path) Load(string? explicitPath = null)
    {
        foreach (var candidate in CandidatePaths(explicitPath))
        {
            if (!File.Exists(candidate)) continue;
            var stamp = AppPaths.Signature(candidate);
            if (stamp is null) continue;
            lock (_lock)
            {
                if (_cache.TryGetValue(candidate, out var hit) && hit.stamp == stamp.Value)
                    return (hit.book, candidate);
            }
            try
            {
                var stored = File.ReadAllText(candidate, Encoding.UTF8);
                string text;
                try
                {
                    text = BadgeCipher.Open(stored);
                }
                catch (Exception)
                {
                    continue;
                }
                var book = new LinkBook { Path = candidate };
                foreach (var entry in ParseText(text)) book.Add(entry);
                if (!BadgeCipher.IsProtected(stored) && LooksLikeBadgeList(stored))
                    Save(book.Entries, candidate);
                else
                    lock (_lock) _cache[candidate] = (stamp.Value, book);
                return (book, candidate);
            }
            catch (IOException)
            {
            }
        }
        var emptyPath = explicitPath ?? CandidatePaths(null)[0];
        return (new LinkBook { Path = null }, emptyPath);
    }

    public string Save(IEnumerable<BadgeEntry> items, string? path = null)
    {
        var target = path ?? CandidatePaths(null)[0];
        var body = string.Concat(items.Select(FormatEntry));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
        var tmp = target + ".tmp";
        File.WriteAllText(tmp, BadgeCipher.Protect(Header + body), new UTF8Encoding(false));
        File.Move(tmp, target, true);
        lock (_lock) _cache.Remove(target);
        return target;
    }

    public void Invalidate()
    {
        lock (_lock) _cache.Clear();
    }

    public static IReadOnlyList<string> CandidatePaths(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath)) return [explicitPath!];
        var list = new List<string> { AppPaths.BadgesPath, System.IO.Path.Combine(Environment.CurrentDirectory, DefaultFile) };
        return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool LooksLikeBadgeList(string text)
        => text.Contains("http", StringComparison.OrdinalIgnoreCase) || text.Contains("# id:", StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<BadgeEntry> ParseText(string text)
    {
        var entries = new List<BadgeEntry>();
        string? pending = null;
        string? pendingId = null;
        int? pendingCooldown = null;
        int? pendingDuration = null;
        string? pendingHotkey = null;
        DateTime? pendingAdded = null;
        DateTime? pendingModified = null;
        var hasTime = false;
        foreach (var raw in text.Split('\n'))
        {
            var line = Clean(raw);
            if (line.Length == 0) continue;
            if (line.StartsWith("# id:", StringComparison.OrdinalIgnoreCase))
            {
                var rawId = line["# id:".Length..].Trim();
                pendingId = Guid.TryParse(rawId, out var parsed) ? parsed.ToString("D") : null;
                continue;
            }
            if (line.StartsWith("# time:", StringComparison.OrdinalIgnoreCase))
            {
                (pendingCooldown, pendingDuration) = ParseTimeLine(line["# time:".Length..]);
                hasTime = true;
                continue;
            }
            if (line.StartsWith("# hotkey:", StringComparison.OrdinalIgnoreCase))
            {
                pendingHotkey = line["# hotkey:".Length..].Trim();
                continue;
            }
            if (line.StartsWith("# added:", StringComparison.OrdinalIgnoreCase))
            {
                pendingAdded = long.TryParse(line["# added:".Length..].Trim(), out var ticks)
                    ? new DateTime(ticks, DateTimeKind.Utc)
                    : null;
                continue;
            }
            if (line.StartsWith("# modified:", StringComparison.OrdinalIgnoreCase))
            {
                pendingModified = long.TryParse(line["# modified:".Length..].Trim(), out var ticks)
                    ? new DateTime(ticks, DateTimeKind.Utc)
                    : null;
                continue;
            }
            if (line.StartsWith('#') || line.StartsWith("//"))
            {
                pendingId = null;
                pendingHotkey = null;
                pendingAdded = null;
                pendingModified = null;
                hasTime = false;
                continue;
            }
            if (IsUrl(line))
            {
                var name = pending ?? $"徽章 {entries.Count + 1}";
                entries.Add(CreateEntry(name, NormaliseUrl(line), pendingId, hasTime, pendingCooldown, pendingDuration, pendingHotkey, pendingAdded, pendingModified));
                pending = null;
                pendingId = null;
                pendingHotkey = null;
                pendingAdded = null;
                pendingModified = null;
                hasTime = false;
                continue;
            }
            var (pairName, pairUrl) = SplitPair(line);
            if (!string.IsNullOrEmpty(pairUrl))
            {
                entries.Add(CreateEntry(string.IsNullOrWhiteSpace(pairName)
                    ? $"徽章 {entries.Count + 1}" : pairName, pairUrl!, pendingId, hasTime, pendingCooldown, pendingDuration, pendingHotkey, pendingAdded, pendingModified));
                pending = null;
                pendingId = null;
                pendingHotkey = null;
                pendingAdded = null;
                pendingModified = null;
                hasTime = false;
            }
            else
            {
                pending = line.Trim(NameTrim.ToCharArray());
            }
        }
        return entries;
    }

    private static string FormatEntry(BadgeEntry entry)
    {
        var time = entry.TimingKnown
            ? $"# time:c={FormatOptional(entry.CooldownSeconds)};d={FormatOptional(entry.DurationSeconds)}\n"
            : string.Empty;
        var hotkey = string.IsNullOrWhiteSpace(entry.Hotkey) ? string.Empty : $"# hotkey:{entry.Hotkey}\n";
        var added = entry.AddedKnown ? $"# added:{entry.AddedAt.Ticks}\n" : string.Empty;
        var modified = entry.ModifiedAt is DateTime modifiedAt && modifiedAt != default
            ? $"# modified:{modifiedAt.Ticks}\n"
            : string.Empty;
        return $"# id:{entry.Id}\n{time}{hotkey}{added}{modified}{entry.Name}\n{entry.Url}\n\n";
    }

    private static string FormatOptional(int? value) => value?.ToString() ?? string.Empty;

    private static (int? Cooldown, int? Duration) ParseTimeLine(string text)
    {
        int? cooldown = null;
        int? duration = null;
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var split = part.Split('=', 2);
            if (split.Length != 2) continue;
            int? value = split[1].Length == 0 ? null : int.TryParse(split[1], out var number) ? number : null;
            if (split[0] == "c") cooldown = value;
            if (split[0] == "d") duration = value;
        }
        return (cooldown, duration);
    }

    private static BadgeEntry CreateEntry(
        string name, string url, string? id, bool hasTime, int? cooldown, int? duration, string? hotkey, DateTime? added, DateTime? modified)
    {
        var entry = new BadgeEntry(name, url, id);
        if (!string.IsNullOrWhiteSpace(hotkey)) entry.Hotkey = hotkey;
        if (added is DateTime at)
        {
            entry.AddedAt = at;
            entry.AddedKnown = true;
        }
        if (modified is DateTime modifiedAt)
            entry.ModifiedAt = modifiedAt;
        if (!hasTime) return entry;
        entry.TimingKnown = true;
        entry.CooldownSeconds = cooldown;
        entry.DurationSeconds = duration;
        return entry;
    }

    public static bool TryAddScheme(string text, out string url)
    {
        var trimmed = text.Trim().TrimStart('/');
        url = trimmed;
        if (trimmed.Length == 0) return false;
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return false;
        if (!trimmed.Contains(SkyHost, StringComparison.OrdinalIgnoreCase)) return false;
        url = "https://" + trimmed;
        return true;
    }

    public static (bool ok, string note) CheckUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return (false, "链接为空");
        if (!IsUrl(url)) return (false, "不是 http/https 链接");
        if (url.Any(char.IsWhiteSpace)) return (false, "链接中包含空格或换行");
        if (!url.Contains(SkyHost, StringComparison.Ordinal))
            return (true, $"主机不是 {SkyHost}，确认这是光遇徽章链接");
        if (!url.Contains("?s=", StringComparison.Ordinal))
            return (false, "缺少 s= 参数，可能不是完整的徽章链接");
        return (true, string.Empty);
    }

    public static string Describe(BadgeEntry entry)
    {
        var uid = UidRegex.Match(entry.Url);
        if (uid.Success) return "UID " + uid.Groups[1].Value.ToUpperInvariant();
        var tag = TagRegex.Match(entry.Url);
        if (tag.Success) return "标签 " + tag.Groups[1].Value.ToUpperInvariant();
        return entry.Url.Length > 24 ? entry.Url[..24] + "..." : entry.Url;
    }

    private static string Clean(string line) => line.Replace("\uFEFF", string.Empty).Trim();

    private static bool IsUrl(string text)
        => UrlPrefixes.Any(prefix => text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static string NormaliseUrl(string url) => url.Trim().Trim(TrailingJunk.ToCharArray());

    private static (string name, string? url) SplitPair(string line)
    {
        var parts = PairSplit.Split(line, 2);
        if (parts.Length == 2 && IsUrl(parts[1]))
            return (parts[0].Trim(NameTrim.ToCharArray()), NormaliseUrl(parts[1]));

        var low = line.ToLowerInvariant();
        foreach (var prefix in UrlPrefixes)
        {
            var index = low.IndexOf(prefix, StringComparison.Ordinal);
            if (index > 0)
                return (line[..index].Trim(NameTrim.ToCharArray()), NormaliseUrl(line[index..]));
        }
        return (string.Empty, null);
    }
}
