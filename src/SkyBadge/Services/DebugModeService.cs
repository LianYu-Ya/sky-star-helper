namespace SkyBadge.Services;

/// <summary>
/// 只在本次运行有效，不会写入配置。每次打开程序时默认关闭。
/// </summary>
public sealed class DebugModeService
{
    public bool Enabled { get; private set; }

    public event EventHandler? Changed;

    public void SetEnabled(bool enabled)
    {
        if (Enabled == enabled) return;
        Enabled = enabled;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
