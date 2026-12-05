namespace SkyBadge.Services;

/// <summary>
/// 只在本次运行有效。程序重新打开后是关闭的，不会写入配置。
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
