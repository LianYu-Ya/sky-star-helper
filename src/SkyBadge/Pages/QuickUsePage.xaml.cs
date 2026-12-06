using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using SkyBadge.Controls;
using SkyBadge.Infrastructure;
using SkyBadge.Models;
using SkyBadge.Services;
using SkyBadge.ViewModels;

namespace SkyBadge.Pages;

public partial class QuickUsePage : SmoothScrollPage
{
    public QuickUseChrome Chrome { get; } = new();

    public QuickUsePage()
    {
        InitializeComponent();
        DataContext = BadgePageViewModel.Shared;
    }

    private void CaptureHotkey(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;
        if (key is Key.Escape or Key.Back or Key.Delete)
        {
            Chrome.ApplyHotkey(string.Empty);
            return;
        }

        var modifiers = Keyboard.Modifiers;
        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
            return;
        Chrome.ApplyHotkey(HotkeyGesture.Format(modifiers, key));
    }

    private void CommitRotation(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox box) return;
        BindingOperations.GetBindingExpression(box, TextBox.TextProperty)?.UpdateSource();
        e.Handled = true;
    }

    private void ResetRotation(object sender, RoutedEventArgs e) => Chrome.ResetRotation();

    private void RotateLeft(object sender, RoutedEventArgs e) => Chrome.Nudge(-30);

    private void RotateRight(object sender, RoutedEventArgs e) => Chrome.Nudge(30);

    private void OnDragBadge(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not BadgeEntry entry) return;
        if (e.LeftButton != MouseButtonState.Pressed) return;
        var ghost = new DragGhost(entry);
        ghost.Follow();
        ghost.Show();
        GiveFeedbackEventHandler feedback = (_, args) =>
        {
            ghost.Follow();
            args.UseDefaultCursors = false;
            Mouse.SetCursor(Cursors.Hand);
            args.Handled = true;
        };
        element.GiveFeedback += feedback;
        try
        {
            DragDrop.DoDragDrop(element, new DataObject("sky-badge", entry.Id), DragDropEffects.Copy);
        }
        finally
        {
            element.GiveFeedback -= feedback;
            Mouse.OverrideCursor = null;
            ghost.Close();
        }
    }
}

public sealed class QuickUseChrome : ObservableObject
{
    private string _hotkeyHint = string.Empty;

    public QuickUseChrome()
    {
        WheelStore.EnsureLoaded();
        WheelStore.Changed += () =>
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.CheckAccess())
                Notify();
            else
                dispatcher.BeginInvoke(Notify);
        };
    }

    public string HotkeyText => string.IsNullOrWhiteSpace(WheelStore.Hotkey) ? "未设置" : WheelStore.Hotkey;

    public string HotkeyHint
    {
        get => _hotkeyHint;
        private set => SetProperty(ref _hotkeyHint, value);
    }

    public int SlotCount
    {
        get => WheelStore.SlotCount;
        set => WheelStore.SetSlotCount(value);
    }

    public double Rotation
    {
        get => WheelStore.RotationDegrees;
        set => WheelStore.SetRotation(value);
    }

    public string RotationInput
    {
        get => WheelStore.RotationDegrees.ToString("0");
        set
        {
            var text = value.Trim().TrimEnd('°', '度');
            if (double.TryParse(text, out var degrees))
                WheelStore.SetRotation(degrees);
            OnPropertyChanged(nameof(RotationInput));
        }
    }

    public void Nudge(double delta) => WheelStore.SetRotation(WheelStore.RotationDegrees + delta);

    public void ResetRotation() => WheelStore.SetRotation(0);

    public void ApplyHotkey(string text)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            WheelStore.SetHotkey(string.Empty);
            AppServices.Hotkeys.Release(WheelStore.HotkeyId);
            HotkeyHint = string.Empty;
            OnPropertyChanged(nameof(HotkeyText));
            return;
        }

        var other = BadgePageViewModel.Shared.Items.FirstOrDefault(item => HotkeyGesture.Same(item.Hotkey, text));
        if (other is not null)
        {
            HotkeyHint = $"和「{other.Name}」的快捷键冲突。";
            return;
        }

        if (!AppServices.Hotkeys.TryBind(WheelStore.HotkeyId, text, out var error))
        {
            HotkeyHint = error ?? "快捷键无法注册。";
            return;
        }

        WheelStore.SetHotkey(text);
        HotkeyHint = string.Empty;
        OnPropertyChanged(nameof(HotkeyText));
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(HotkeyText));
        OnPropertyChanged(nameof(SlotCount));
        OnPropertyChanged(nameof(Rotation));
        OnPropertyChanged(nameof(RotationInput));
    }
}
