using System.Diagnostics;
using System.IO;
using System.Text;
using SkyBadge.Models;

namespace SkyBadge.Services;

/// <summary>
/// 徽章注入编排：自动加载 DLL、安装 Hook、排队 URL、确认 hook.log 中的执行结果。
/// </summary>
public sealed class InjectionService
{
    private readonly ConfigService _config;
    private readonly ProcessInjector _injector;
    private readonly HookClient _hook;
    private readonly Logger _logger;

    private readonly object _stateLock = new();
    private readonly Dictionary<int, bool> _injectState = new();
    private bool _injecting;

    public InjectionService(ConfigService config, ProcessInjector injector, HookClient hook, Logger logger)
    {
        _config = config;
        _injector = injector;
        _hook = hook;
        _logger = logger;
    }

    public async Task<BadgeStatus> GetStatusAsync()
    {
        var pid = _injector.SkyPid(force: true);
        var module = false;
        string? ping = null;
        var connected = false;
        int? ticks = null;

        if (pid > 0)
        {
            module = _injector.IsModuleLoaded(pid, "sky_hook.dll");
            ping = await _hook.PingAsync();
            connected = ping?.Contains("main=1", StringComparison.Ordinal) == true;
            if (connected) module = true;
            if (ping is not null)
            {
                var index = ping.IndexOf("ticks=", StringComparison.Ordinal);
                if (index >= 0 && int.TryParse(ping[(index + 6)..], out var value)) ticks = value;
            }
        }

        return new BadgeStatus(pid, module, connected, ping, ticks, _injector.IsAdmin);
    }

    public async Task<bool?> TryAutoInjectAsync(bool force = false)
    {
        if (!OperatingSystem.IsWindows()) return null;
        var dllPath = AppPaths.DllPath;
        if (!File.Exists(dllPath))
        {
            _logger.Log("  × 同目录下找不到 sky_hook.dll");
            return false;
        }

        var pid = _injector.SkyPid(force);
        if (pid <= 0) return null;
        if (_injector.IsModuleLoaded(pid, "sky_hook.dll")) return true;

        lock (_stateLock)
        {
            if (_injectState.TryGetValue(pid, out var previous))
            {
                if (previous) return true;
                if (!force) return false;
            }
            if (_injecting) return null;
            _injecting = true;
        }

        try
        {
            _logger.Log($"  [hook] 正在向 Sky.exe (PID {pid}) 注入 sky_hook.dll …");
            var ok = await Task.Run(() => _injector.Inject(pid, dllPath, m => _logger.Log(m)));
            lock (_stateLock) _injectState[pid] = ok;
            return ok;
        }
        finally
        {
            lock (_stateLock) _injecting = false;
        }
    }

    public async Task<string?> WaitForHookAsync(TimeSpan? timeout, bool announce = false)
    {
        var watch = Stopwatch.StartNew();
        var nextInject = TimeSpan.Zero;
        var warned = false;

        while (true)
        {
            var ping = await _hook.PingAsync();
            if (ping is not null && ping.Contains("main=1", StringComparison.Ordinal))
            {
                if (announce) _logger.Log($"✓ Hook 已连接（{ping}）");
                return ping;
            }

            if (OperatingSystem.IsWindows() && watch.Elapsed >= nextInject)
            {
                nextInject = watch.Elapsed + TimeSpan.FromSeconds(2);
                if (_injector.SkyPid() > 0) await TryAutoInjectAsync();
            }

            if (!warned)
            {
                _logger.Log("! Hook 尚未连接，等待游戏完成注入…", LogKind.Warning);
                _logger.Log("  Windows 下会自动注入；若失败，请以管理员身份运行本程序。");
                warned = true;
            }

            if (timeout is not null && watch.Elapsed >= timeout.Value) return null;

            var delay = watch.Elapsed < TimeSpan.FromSeconds(1) ? 120
                : watch.Elapsed < TimeSpan.FromSeconds(3) ? 250 : 500;
            await Task.Delay(delay);
        }
    }

    public async Task<bool> InstallHookAsync()
    {
        var mode = _config.GetString("game", "hook_mode", "auto").ToLowerInvariant();
        if (mode is "auto" or "module")
        {
            _logger.Log("  [注入] 安装 Hook（模块 tick）…");
            var response = await _hook.CommandAsync("hook", TimeSpan.FromSeconds(4), true);
            _logger.Log($"  [注入] {response ?? "无响应"}");
            if (response != "hook OK") return false;

            if (mode != "auto" || await TrampolineAliveAsync()) return true;

            _logger.Log("  [注入] 模块 tick 没有反应，切换到窗口消息 Hook", LogKind.Warning);
            await _hook.CommandAsync("unhook", TimeSpan.FromSeconds(3), true);
            _logger.Log("  [注入] 安装 Hook（窗口消息）…");
            response = await _hook.CommandAsync("hookwnd", TimeSpan.FromSeconds(4), true);
            _logger.Log($"  [注入] {response ?? "无响应"}");
            if (response != "hook OK")
            {
                _logger.Log("  × 当前 Hook 版本不支持窗口消息 Hook", LogKind.Error);
                return false;
            }
        }
        return true;
    }

    private async Task<int?> TickCountAsync()
    {
        var ping = await _hook.PingAsync();
        if (ping is null) return null;
        var index = ping.IndexOf("ticks=", StringComparison.Ordinal);
        if (index < 0) return null;
        return int.TryParse(ping[(index + 6)..], out var value) ? value : null;
    }

    private async Task<bool> TrampolineAliveAsync(double waitSeconds = 1.0)
    {
        var first = await TickCountAsync();
        if (first is null) return false;
        await Task.Delay(TimeSpan.FromSeconds(waitSeconds));
        var second = await TickCountAsync();
        return second is not null && second > first;
    }

    public async Task<bool> InjectUrlAsync(string url)
    {
        var retry = _config.GetDouble("game", "hook_retry_timeout", 12.0);
        var ping = await WaitForHookAsync(TimeSpan.FromSeconds(retry));
        if (ping is null)
        {
            _logger.Log("  × Hook 不可用，注入已取消", LogKind.Error);
            return false;
        }

        _logger.Log($"  [状态] {ping}");
        if (ping.Contains("hook=0", StringComparison.Ordinal) && !await InstallHookAsync())
            return false;

        var logFile = AppPaths.FindRuntimeFile("hook.log");
        if (logFile is null)
        {
            _logger.Log("  × 找不到 hook.log", LogKind.Error);
            return false;
        }

        // 先记录偏移，避免 Hook 很快写入时把本次命令算进旧内容。
        var offset = new FileInfo(logFile).Length;
        var queueDeadline = DateTime.UtcNow.AddSeconds(5);
        while (true)
        {
            var response = await _hook.CommandAsync("inject " + url, TimeSpan.FromSeconds(3), true);
            if (response is null)
            {
                _logger.Log("  ! 注入时 Hook 断开，等待重连…", LogKind.Warning);
                if (await WaitForHookAsync(TimeSpan.FromSeconds(retry)) is null) return false;
                if (DateTime.UtcNow >= queueDeadline) return false;
                continue;
            }

            _logger.Log($"  [inject] {response}");
            if (response.StartsWith("queued", StringComparison.OrdinalIgnoreCase)) break;
            if (response.Equals("busy", StringComparison.OrdinalIgnoreCase)
                && DateTime.UtcNow < queueDeadline)
            {
                await Task.Delay(120);
                continue;
            }
            break;
        }

        var injectTimeout = _config.GetDouble("nfc", "inject_timeout", 10.0);
        var anchor = "CMD:inject " + url;
        var deadline = DateTime.UtcNow.AddSeconds(injectTimeout);
        var anchorSeen = false;

        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(120);
            var (newOffset, lines) = await ReadNewLinesAsync(logFile, offset);
            offset = newOffset;
            foreach (var line in lines)
            {
                if (line.Contains("CMD:inject", StringComparison.Ordinal)
                    || line.Contains("INJECT", StringComparison.Ordinal)
                    || line.Contains("queued", StringComparison.Ordinal))
                    _logger.Log($"  [log] {line}", LogKind.Dim);
                if (line.Contains(anchor, StringComparison.Ordinal)) anchorSeen = true;
                if (anchorSeen && line.Contains("INJECT done", StringComparison.Ordinal))
                {
                    _logger.Log("  ✓ 游戏已执行这次徽章", LogKind.Success);
                    return true;
                }
            }
        }

        if (anchorSeen)
        {
            _logger.Log("  × 注入未执行（仍停在 queued）", LogKind.Error);
            _logger.Log("    提示：把游戏切到前台，动一下鼠标或走两步再试。");
        }
        else
        {
            _logger.Log("  × hook.log 中没有出现本次注入命令", LogKind.Error);
        }
        return false;
    }

    public async Task DiagnoseAsync()
    {
        var status = await GetStatusAsync();
        if (status.Pid <= 0)
        {
            _logger.Log("游戏没在运行，先启动光遇", LogKind.Warning);
            return;
        }

        _logger.Log($"游戏进程 PID {status.Pid}");
        var injected = await TryAutoInjectAsync(force: true);
        _logger.Log("加载 sky_hook.dll：" + (injected switch
        {
            true => "成功",
            false => "失败",
            _ => "游戏未就绪",
        }));

        var ping = await _hook.CommandAsync("ping", TimeSpan.FromSeconds(2), quiet: false);
        _logger.Log($"ping：{ping ?? "无响应（DLL 没加载？）"}");
        if (ping is not null && ping.Contains("fn=0x0", StringComparison.Ordinal))
        {
            _logger.Log("→ fn=0x0，锚点已失效，正在导出内存段…", LogKind.Warning);
            var response = await _hook.CommandAsync("dump", TimeSpan.FromSeconds(180), true);
            if (response == "dump OK")
            {
                _logger.Log("✓ 内存段已导出到 %APPDATA%\\sky-badge\\dump", LogKind.Success);
                _logger.Log("  把这个目录发给维护者，就能重新定位锚点");
            }
            else
            {
                _logger.Log($"dump：{response ?? "无响应"}", LogKind.Error);
                _logger.Log("  如果 DLL 是旧版本（之前就加载过），请完全退出游戏重开再试");
            }
        }
    }

    public IReadOnlyList<string> ReadHookLog(int limit = 200)
    {
        var path = AppPaths.FindRuntimeFile("hook.log");
        if (path is null) return Array.Empty<string>();
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > 262144) stream.Seek(-262144, SeekOrigin.End);
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            var lines = reader.ReadToEnd().Replace("\r", string.Empty).Split('\n');
            return lines.Where(l => l.Length > 0).TakeLast(limit).ToList();
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
    }

    private static async Task<(long offset, List<string> lines)> ReadNewLinesAsync(string path, long offset)
    {
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 4096, true);
            if (stream.Length < offset) offset = 0;
            stream.Seek(offset, SeekOrigin.Begin);
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            var text = Encoding.UTF8.GetString(ms.ToArray()).Replace("\r", string.Empty);
            var lines = text.Split('\n').Where(l => l.Length > 0).ToList();
            return (offset + ms.Length, lines);
        }
        catch (IOException)
        {
            return (offset, new List<string>());
        }
    }
}
