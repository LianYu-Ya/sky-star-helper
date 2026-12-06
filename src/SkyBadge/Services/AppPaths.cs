using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SkyBadge.Services;

public sealed record AppSettings(string? DataDir);

public static class AppPaths
{
    private static readonly object SettingsLock = new();
    private static readonly string[] UserDataFiles =
    [
        "badges.txt",
        "config.json",
        "groups.json",
        "usage.json",
        "recent-deleted.json",
        "badge-history.json",
        "icon-choices.json",
    ];

    private static bool _settingsLoaded;
    private static bool _legacyMigrated;
    private static string? _customDataDir;

    public static string AppDir { get; } =
        Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);

    /// <summary>
    /// Hook 运行目录：ipc_port / hook.log / dump 等由 sky_hook.dll 写入。
    /// 协议兼容性原因，这里固定为 SKY_BADGE_DIR 或 %APPDATA%\sky-badge。
    /// </summary>
    public static string DataDir
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("SKY_BADGE_DIR");
            var dir = !string.IsNullOrWhiteSpace(env)
                ? env!
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "sky-badge");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>默认数据目录，放在用户目录里，重装程序不会清掉。</summary>
    public static string DefaultUserDataDir
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SkySaki", "SkyBadge");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>可更改的数据目录：badges.txt 与 config.json 存放位置。</summary>
    public static string UserDataDir
    {
        get
        {
            EnsureSettings();
            if (string.IsNullOrWhiteSpace(_customDataDir))
            {
                var dir = DefaultUserDataDir;
                MigrateLegacyData(dir);
                return dir;
            }
            try
            {
                Directory.CreateDirectory(_customDataDir);
            }
            catch
            {
                // 目标盘暂时不可用时保留路径，写入时会给出明确错误。
            }
            return _customDataDir;
        }
    }

    public static bool HasCustomDataDir
    {
        get
        {
            EnsureSettings();
            return !string.IsNullOrWhiteSpace(_customDataDir);
        }
    }

    public static string SettingsPath
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("SKY_BADGE_SETTINGS");
            if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SkySaki", "SkyBadge", "settings.json");
        }
    }

    public static string DllPath => Path.Combine(AppDir, "sky_hook.dll");
    public static string BadgesPath => Path.Combine(UserDataDir, "badges.txt");
    public static string ConfigPath => Path.Combine(UserDataDir, "config.json");
    public static string ReadmePath => Path.Combine(AppDir, "使用说明.txt");

    public static string AppearancePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkySaki", "SkyBadge", "appearance.json");

    public static string BadgeViewPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkySaki", "SkyBadge", "badge-view.txt");

    public static string BadgeSortPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkySaki", "SkyBadge", "badge-sort.txt");

    public static string BadgeListSortPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkySaki", "SkyBadge", "badge-list-sort.txt");

    public static string WheelPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkySaki", "SkyBadge", "wheel.txt");

    public static string BadgeListOrderPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkySaki", "SkyBadge", "badge-list-order.txt");

    public static string DisclaimerPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkySaki", "SkyBadge", "disclaimer.json");

    public static event EventHandler? DataDirectoryChanged;

    /// <summary>
    /// 切换徽章/配置的数据目录。null 表示恢复默认（用户目录）。
    /// 旧文件会复制到新目录；切到新目录时不覆盖目标已有文件。
    /// </summary>
    public static void SetUserDataDir(string? directory)
    {
        EnsureSettings();
        var target = string.IsNullOrWhiteSpace(directory)
            ? null
            : Path.GetFullPath(directory);
        if (target is not null) Directory.CreateDirectory(target);

        var oldDir = UserDataDir;
        var newDir = target ?? DefaultUserDataDir;
        if (string.Equals(oldDir, newDir, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.Equals(_customDataDir, target, StringComparison.OrdinalIgnoreCase))
            {
                _customDataDir = target;
                SaveSettings();
                DataDirectoryChanged?.Invoke(null, EventArgs.Empty);
            }
            return;
        }

        // 切回默认目录时带走当前正在用的数据；
        // 切到新目录时不覆盖目标已有文件，避免误删用户数据。
        var overwrite = target is null;
        foreach (var name in UserDataFiles)
            CopyIfPresent(Path.Combine(oldDir, name), Path.Combine(newDir, name), overwrite);
        CopyIconFolder(Path.Combine(oldDir, "badge-icons"), Path.Combine(newDir, "badge-icons"), overwrite);

        var previous = _customDataDir;
        _customDataDir = target;
        try
        {
            SaveSettings();
        }
        catch
        {
            _customDataDir = previous;
            throw;
        }
        DataDirectoryChanged?.Invoke(null, EventArgs.Empty);
    }

    public static IReadOnlyList<string> RuntimeDirs
    {
        get
        {
            var dirs = new List<string>();
            var env = Environment.GetEnvironmentVariable("SKY_BADGE_DIR");
            if (!string.IsNullOrWhiteSpace(env)) dirs.Add(Path.GetFullPath(env!));
            dirs.Add(DataDir);
            return dirs;
        }
    }

    public static string? FindRuntimeFile(string name)
    {
        foreach (var dir in RuntimeDirs)
        {
            var path = Path.Combine(dir, name);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    public static (long mtime, long size)? Signature(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            return (info.LastWriteTimeUtc.Ticks, info.Length);
        }
        catch
        {
            return null;
        }
    }

    private static void EnsureSettings()
    {
        if (_settingsLoaded) return;
        lock (SettingsLock)
        {
            if (_settingsLoaded) return;
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var settings = JsonSerializer.Deserialize<AppSettings>(
                        File.ReadAllText(SettingsPath));
                    if (!string.IsNullOrWhiteSpace(settings?.DataDir))
                        _customDataDir = Path.GetFullPath(settings.DataDir);
                }
            }
            catch
            {
                _customDataDir = null;
            }
            _settingsLoaded = true;
        }
    }

    private static void SaveSettings()
    {
        var dir = Path.GetDirectoryName(SettingsPath);
        if (dir is not null) Directory.CreateDirectory(dir);
        File.WriteAllText(SettingsPath,
            JsonSerializer.Serialize(new AppSettings(_customDataDir),
                new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void MigrateLegacyData(string destDir)
    {
        if (_legacyMigrated) return;
        _legacyMigrated = true;
        if (string.Equals(AppDir, destDir, StringComparison.OrdinalIgnoreCase)) return;
        foreach (var name in UserDataFiles)
            CopyIfPresent(Path.Combine(AppDir, name), Path.Combine(destDir, name), false);
        CopyIconFolder(Path.Combine(AppDir, "badge-icons"), Path.Combine(destDir, "badge-icons"), false);
    }

    private static void CopyIconFolder(string sourceDir, string destDir, bool overwrite)
    {
        if (!Directory.Exists(sourceDir)) return;
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.EnumerateFiles(sourceDir))
            CopyIfPresent(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite);
    }

    private static void CopyIfPresent(string source, string destination, bool overwrite)
    {
        if (!File.Exists(source)) return;
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase)) return;
        if (!overwrite && File.Exists(destination)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, overwrite);
    }
}
