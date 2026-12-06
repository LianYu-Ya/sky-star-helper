namespace SkyBadge.Services;

public static class AppServices
{
    public static Logger Logger { get; } = new();
    public static ConfigService Config { get; } = new();
    public static LinksService Links { get; } = new();
    public static ProcessInjector Injector { get; } = new();
    public static HookClient Hook { get; } = new(Logger);
    public static InjectionService Injection { get; } = new(Config, Injector, Hook, Logger);
    public static StatusService Status { get; } = new(Injection, Logger);
    public static InjectionCoordinator Coordinator { get; } = new(Injection, Status, Logger);
    public static ThemeService Theme { get; } = new(Logger);
    public static UsageStore Usage { get; } = new();
    public static IconChoiceStore IconChoices { get; } = new();
    public static DeletedBadgeStore Deleted { get; } = new();
    public static BadgeHistoryStore History { get; } = new();
    public static DebugModeService Debug { get; } = new();
    public static HotkeyService Hotkeys { get; } = new();

    private static bool _initialized;

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;
        Logger.Log("光遇徽章助手 2.0（WPF）已启动", Models.LogKind.Dim);
        Theme.Initialize();
        AppPaths.DataDirectoryChanged += (_, _) =>
        {
            Links.Invalidate();
            Config.Invalidate();
            Usage.Reload();
            IconChoices.Reload();
            Deleted.Reload();
            History.Reload();
        };
    }
}
