using SkyBadge.Models;

namespace SkyBadge.Services;

public sealed class StatusService
{
    private readonly InjectionService _injection;
    private readonly Logger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public StatusService(InjectionService injection, Logger logger)
    {
        _injection = injection;
        _logger = logger;
    }

    public BadgeStatus Current { get; private set; } = BadgeStatus.Empty;

    public event EventHandler<BadgeStatus>? Changed;

    public async Task<BadgeStatus> RefreshAsync(bool silent = false)
    {
        if (!await _gate.WaitAsync(0)) return Current;
        try
        {
            var status = await _injection.GetStatusAsync();
            Current = status;
            Changed?.Invoke(this, status);
            return status;
        }
        catch (Exception ex)
        {
            if (!silent) _logger.Log(ex.ToString(), LogKind.Error);
            return Current;
        }
        finally
        {
            _gate.Release();
        }
    }
}
