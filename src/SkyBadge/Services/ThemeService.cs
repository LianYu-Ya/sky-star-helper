using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using SkyBadge.Models;

namespace SkyBadge.Services;

public sealed class ThemeService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly Logger _logger;

    public ThemeService(Logger logger)
    {
        _logger = logger;
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
    }

    public string Preference { get; private set; } = "Light";
    public bool CloseToTray { get; private set; } = true;
    public string CurrentTheme { get; private set; } = "Light";
    public bool IsDark => string.Equals(CurrentTheme, "Dark", StringComparison.OrdinalIgnoreCase);

    public event EventHandler<string>? Changed;
    public event EventHandler? CloseBehaviorChanged;

    public void Initialize()
    {
        var settings = LoadSettings();
        CloseToTray = settings.CloseToTray;
        Apply(settings.Theme, save: false);
    }

    public void SetCloseToTray(bool closeToTray)
    {
        if (CloseToTray == closeToTray) return;
        CloseToTray = closeToTray;
        SaveAppearance();
        CloseBehaviorChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Apply(string theme, bool save = true)
    {
        Preference = Normalize(theme);
        var resolved = Preference == "System" ? (SystemUsesDark() ? "Dark" : "Light") : Preference;
        CurrentTheme = resolved;
        var applicationTheme = resolved == "Dark" ? ApplicationTheme.Dark : ApplicationTheme.Light;
        try
        {
            ApplicationThemeManager.Apply(applicationTheme, WindowBackdropType.Mica, true);
            ApplicationAccentColorManager.Apply(
                Color.FromRgb(0x2F, 0x6F, 0xEB), applicationTheme, false, false);
        }
        catch (Exception ex)
        {
            _logger.Log("主题应用失败：" + ex.Message, LogKind.Warning);
        }

        if (save) SaveAppearance();
        Changed?.Invoke(this, Preference);
    }

    public void Toggle() => Apply(IsDark ? "Light" : "Dark");

    private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (!string.Equals(Preference, "System", StringComparison.OrdinalIgnoreCase)) return;
        if (e.Category is not UserPreferenceCategory.General and not UserPreferenceCategory.VisualStyle) return;
        Application.Current?.Dispatcher.BeginInvoke(() => Apply("System", save: false));
    }

    private static string Normalize(string theme)
    {
        if (string.Equals(theme, "Dark", StringComparison.OrdinalIgnoreCase)) return "Dark";
        if (string.Equals(theme, "System", StringComparison.OrdinalIgnoreCase)) return "System";
        return "Light";
    }

    private static bool SystemUsesDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
        }
        catch
        {
            return false;
        }
    }

    private static AppearanceSettings LoadSettings()
    {
        try
        {
            var path = AppPaths.AppearancePath;
            if (!File.Exists(path)) return new AppearanceSettings();
            var settings = JsonSerializer.Deserialize<AppearanceSettings>(File.ReadAllText(path));
            return settings ?? new AppearanceSettings();
        }
        catch
        {
            return new AppearanceSettings();
        }
    }

    private void SaveAppearance()
    {
        try
        {
            var path = AppPaths.AppearancePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(
                new AppearanceSettings(Preference, CloseToTray), JsonOptions));
        }
        catch (Exception ex)
        {
            _logger.Log("保存外观设置失败：" + ex.Message, LogKind.Warning);
        }
    }
}
