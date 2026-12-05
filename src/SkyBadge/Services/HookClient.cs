using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SkyBadge.Services;

/// <summary>
/// 与 sky_hook.dll 的本地 TCP 文本协议客户端。
/// 命令：ping / hook / hookwnd / unhook / load / find / dump / inject &lt;url&gt;
/// </summary>
public sealed class HookClient
{
    private readonly Logger _logger;
    private readonly object _lock = new();
    private int? _port;

    public HookClient(Logger logger) => _logger = logger;

    public Task<string?> PingAsync() =>
        CommandAsync("ping", TimeSpan.FromMilliseconds(1500), quiet: true);

    public async Task<string?> CommandAsync(string command, TimeSpan? timeout = null, bool quiet = false)
    {
        Exception? lastError = null;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var port = GetPort();
            if (port is null)
            {
                if (!quiet) _logger.Log("  × 找不到 ipc_port，Hook 还没启动");
                return null;
            }

            try
            {
                using var cts = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(3));
                using var client = new TcpClient();
                await client.ConnectAsync(IPAddress.Loopback, port.Value, cts.Token);
                await using var stream = client.GetStream();
                var payload = Encoding.UTF8.GetBytes(command + "\n");
                await stream.WriteAsync(payload, cts.Token);

                var buffer = new byte[8192];
                var read = await stream.ReadAsync(buffer.AsMemory(), cts.Token);
                if (read > 0)
                {
                    var response = Encoding.UTF8.GetString(buffer, 0, read).Trim();
                    if (response.Length > 0) return response;
                }
                ResetPort();
            }
            catch (OperationCanceledException ex)
            {
                lastError = ex;
                ResetPort();
            }
            catch (Exception ex)
            {
                lastError = ex;
                ResetPort();
            }
        }

        if (!quiet)
            _logger.Log($"  × IPC 连接失败：{lastError?.Message ?? "无响应"}");
        return null;
    }

    private int? GetPort()
    {
        lock (_lock)
        {
            _port ??= ReadPort();
            return _port;
        }
    }

    private void ResetPort()
    {
        lock (_lock) _port = null;
    }

    private static int? ReadPort()
    {
        var path = AppPaths.FindRuntimeFile("ipc_port");
        if (path is null) return null;
        try
        {
            var text = File.ReadAllText(path).Trim();
            if (int.TryParse(text, out var port) && port is > 0 and < 65536) return port;
        }
        catch (IOException)
        {
        }
        return null;
    }
}
