using System.Windows;
using DisplaySwitcher.App.Views;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Models;
using DisplaySwitcher.Core.Profiles;

namespace DisplaySwitcher.App.Services;

/// <summary>Small façade for dialogs, status messages and notifications used by view models.</summary>
public sealed class AppUi
{
    private readonly DisplayController _controller;

    public AppUi(DisplayController controller)
    {
        _controller = controller;
    }

    /// <summary>Receives status messages (message, isError). Set by the main view model.</summary>
    public Action<string, bool>? StatusSink { get; set; }

    /// <summary>Shows a tray notification. Set by the tray service.</summary>
    public Action<string, bool>? NotificationSink { get; set; }

    public Func<bool> IsMainWindowVisible { get; set; } = () => false;

    public void ShowStatus(string message) => StatusSink?.Invoke(message, false);

    public void ShowError(string message) => StatusSink?.Invoke(message, true);

    /// <summary>Status bar when the window is visible, otherwise a tray notification.</summary>
    public void Notify(string message, bool isError)
    {
        StatusSink?.Invoke(message, isError);
        if (!IsMainWindowVisible())
        {
            NotificationSink?.Invoke(message, isError);
        }
    }

    public void CopyToClipboard(string text, string? message = null)
    {
        try
        {
            Clipboard.SetText(text);
            ShowStatus(message ?? Loc.T("Ui.Copied"));
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            ShowError(Loc.T("Ui.ClipboardBusy"));
        }
    }

    public bool Confirm(string message, string title) =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public DisplayInfo? PickDisplay(DisplayInventory inventory, string prompt)
    {
        var window = new PickDisplayWindow(inventory, prompt) { Owner = Application.Current.MainWindow?.IsVisible == true ? Application.Current.MainWindow : null };
        return window.ShowDialog() == true ? window.SelectedDisplay : null;
    }

    public Task ApplyProfileAsync(string profileId) => _controller.ApplyProfileAsync(profileId, ConfirmIncompleteAsync);

    /// <summary>Applies a layout that is not (yet) saved, for example the edited current layout.</summary>
    public Task ApplyLayoutAsync(DisplayProfile layout) => _controller.ApplyLayoutAsync(layout, ConfirmIncompleteAsync);

    private Task<bool> ConfirmIncompleteAsync(ResolvedProfile resolved)
    {
        string missing = string.Join(Environment.NewLine, resolved.Missing.Select(m => Loc.F("Ui.IncompleteMissing", m.Name))
            .Concat(resolved.Ambiguous.Select(m => Loc.F("Ui.IncompleteAmbiguous", m.Name))));
        string text = Loc.F("Ui.Incomplete", resolved.Profile.Name, missing);
        bool ok = MessageBox.Show(text, AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
        return Task.FromResult(ok);
    }

    /// <summary>"Keep these display settings?" with automatic revert after the timeout.</summary>
    public Task<bool> ConfirmChangeAsync(string description, int timeoutSeconds)
    {
        var window = new ConfirmChangesWindow(description, timeoutSeconds);
        return window.AskAsync();
    }
}
