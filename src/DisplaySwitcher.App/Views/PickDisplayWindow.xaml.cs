using System.Windows;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.App.Views;

public partial class PickDisplayWindow : Window
{
    public PickDisplayWindow(DisplayInventory inventory, string prompt)
    {
        InitializeComponent();
        PromptText.Text = prompt;
        DisplayList.ItemsSource = inventory.Displays.Select((d, i) => new Option(
            d,
            $"{i + 1}. {d.FriendlyName}",
            $"{d.Manufacturer} · {d.Identity.Connection.ToDisplayString()} · {(d.IsActive ? $"{d.ResolutionText} @ {d.RefreshText}" : Loc.T("Pick.TurnedOff"))}")).ToList();
        DisplayList.SelectedIndex = 0;
        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this);
    }

    public DisplayInfo? SelectedDisplay { get; private set; }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (DisplayList.SelectedItem is Option o)
        {
            SelectedDisplay = o.Display;
            DialogResult = true;
        }
    }

    private sealed record Option(DisplayInfo Display, string Title, string Subtitle);
}
