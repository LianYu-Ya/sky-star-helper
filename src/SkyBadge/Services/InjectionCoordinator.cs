using SkyBadge.Models;

namespace SkyBadge.Services;

/// <summary>
/// 串行化注入操作，并把忙碌状态广播给所有页面。
/// </summary>
public sealed class InjectionCoordinator
{
    private readonly InjectionService _injection;
    private readonly StatusService _status;
    private readonly Logger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _busy;

    public InjectionCoordinator(InjectionService injection, StatusService status, Logger logger)
    {
        _injection = injection;
        _status = status;
        _logger = logger;
    }

    public bool IsBusy => _busy;

    public event EventHandler<bool>? BusyChanged;

    public async Task<bool> InjectEntryAsync(BadgeEntry entry)
    {
        if (!await _gate.WaitAsync(0)) return false;
        SetBusy(true);
        var success = false;
        _logger.Log($"===== {entry.Name} =====");
        try
        {
            var (ok, note) = LinksService.CheckUrl(entry.Url);
            if (!ok)
            {
                _logger.Log("链接无效：" + note, LogKind.Error);
                return false;
            }
            success = await _injection.InjectUrlAsync(entry.Url);
            _logger.Log(success
                    ? "✓ 成功：游戏已执行这次徽章"
                    : "✗ 失败：看上面的日志；若停在 queued，请把游戏切到前台动一下",
                success ? LogKind.Success : LogKind.Error);
            return success;
        }
        catch (Exception ex)
        {
            _logger.Log("✗ 注入过程出现异常：\n" + ex, LogKind.Error);
            return false;
        }
        finally
        {
            SetBusy(false);
            _gate.Release();
            try { await _status.RefreshAsync(true); } catch { }
        }
    }

    public async Task InjectModuleAsync()
    {
        if (!await _gate.WaitAsync(0)) return;
        SetBusy(true);
        _logger.Log("===== 注入模块 =====");
        try
        {
            var result = await _injection.TryAutoInjectAsync(force: true);
            if (result is true)
                _logger.Log("✓ 注入模块已就绪", LogKind.Success);
            else if (result is false)
                _logger.Log("✗ 注入模块失败，请以管理员身份运行后重试", LogKind.Error);
            else
                _logger.Log("游戏没在运行，先启动光遇", LogKind.Warning);
        }
        catch (Exception ex)
        {
            _logger.Log(ex.ToString(), LogKind.Error);
        }
        finally
        {
            SetBusy(false);
            _gate.Release();
            try { await _status.RefreshAsync(true); } catch { }
        }
    }

    public async Task DiagnoseAsync()
    {
        if (!await _gate.WaitAsync(0)) return;
        SetBusy(true);
        _logger.Log("===== 诊断 =====");
        try
        {
            await _injection.DiagnoseAsync();
        }
        catch (Exception ex)
        {
            _logger.Log(ex.ToString(), LogKind.Error);
        }
        finally
        {
            SetBusy(false);
            _gate.Release();
            try { await _status.RefreshAsync(true); } catch { }
        }
    }

    private void SetBusy(bool value)
    {
        if (_busy == value) return;
        _busy = value;
        BusyChanged?.Invoke(this, value);
    }
}
