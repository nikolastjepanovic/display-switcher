using System.Windows.Controls;
using System.Windows.Input;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.App.ViewModels;

namespace DisplaySwitcher.App.Views;

public partial class DashboardView : UserControl
{
    public DashboardView() => InitializeComponent();
}

public partial class HardwareView : UserControl
{
    public HardwareView() => InitializeComponent();
}

public partial class AboutView : UserControl
{
    public AboutView() => InitializeComponent();
}

public partial class ProfilesView : UserControl
{
    public ProfilesView() => InitializeComponent();

    private void OnHotkeyKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not ProfilesViewModel vm)
        {
            return;
        }

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.Back or Key.Delete or Key.Escape)
        {
            vm.EditHotkey = "";
            return;
        }

        if (key == Key.Tab)
        {
            e.Handled = false;
            return;
        }

        if (HotkeyService.GestureFromKeyEvent(e) is { } gesture)
        {
            vm.EditHotkey = gesture;
        }
    }
}

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void OnHotkeyKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm)
        {
            return;
        }

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.Back or Key.Delete or Key.Escape)
        {
            vm.RecoveryHotkey = "";
            return;
        }

        if (key == Key.Tab)
        {
            e.Handled = false;
            return;
        }

        if (HotkeyService.GestureFromKeyEvent(e) is { } gesture)
        {
            vm.RecoveryHotkey = gesture;
        }
    }
}
