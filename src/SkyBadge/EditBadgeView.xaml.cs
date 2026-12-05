using System.Windows.Input;
using SkyBadge.Services;
using SkyBadge.ViewModels;

namespace SkyBadge;

public partial class EditBadgeView
{
    public EditBadgeView() => InitializeComponent();

    private void IgnoreWheel(object sender, MouseWheelEventArgs e) => e.Handled = true;

    private void CaptureHotkey(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        if (DataContext is not BadgePageViewModel viewModel) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;
        if (key is Key.Escape or Key.Back or Key.Delete)
        {
            viewModel.EditHotkey = string.Empty;
            return;
        }

        var modifiers = Keyboard.Modifiers;
        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
        {
            System.Windows.MessageBox.Show("快捷键必须以 Ctrl、Alt 或 Win 开头。", "快捷键",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            return;
        }

        var text = HotkeyGesture.Format(modifiers, key);
        if (viewModel.DescribeHotkey(text) is string conflict)
        {
            System.Windows.MessageBox.Show(conflict, "快捷键冲突",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            return;
        }

        viewModel.EditHotkey = text;
    }
}
