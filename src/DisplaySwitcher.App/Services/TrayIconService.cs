using System.Windows;
using DisplaySwitcher.Core.Localization;
using WinForms = System.Windows.Forms;

namespace DisplaySwitcher.App.Services;

/// <summary>
/// System tray icon with quick actions: profiles, per-display on/off, refresh, settings, exit.
/// The app keeps working from here when the main window is closed.
///
/// The menu is rebuilt each time it opens so it always shows the current state. Old menu
/// items are disposed and the bold font is created once, so reopening the menu never
/// leaks GDI handles.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly DisplayController _controller;
    private readonly AppUi _ui;
    private readonly Action _showWindow;
    private readonly Action _showSettings;
    private readonly Action _exit;
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ContextMenuStrip _menu;
    private readonly System.Drawing.Icon _iconImage;
    private readonly System.Drawing.Font _boldFont;

    public TrayIconService(DisplayController controller, AppUi ui, Action showWindow, Action showSettings, Action exit)
    {
        _controller = controller;
        _ui = ui;
        _showWindow = showWindow;
        _showSettings = showSettings;
        _exit = exit;

        using (var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"))!.Stream)
        {
            _iconImage = new System.Drawing.Icon(stream, WinForms.SystemInformation.SmallIconSize);
        }

        _menu = new WinForms.ContextMenuStrip();
        _boldFont = new System.Drawing.Font(_menu.Font, System.Drawing.FontStyle.Bold);
        _icon = new WinForms.NotifyIcon
        {
            Icon = _iconImage,
            Text = AppInfo.Name,
            Visible = true,
            ContextMenuStrip = _menu,
        };
        _icon.MouseClick += OnIconClick;
        _menu.Opening += OnMenuOpening;
        _ui.NotificationSink = Notify;
        _controller.InventoryChanged += OnInventoryChanged;
        Rebuild();
    }

    private void OnIconClick(object? sender, WinForms.MouseEventArgs e)
    {
        if (e.Button == WinForms.MouseButtons.Left)
        {
            _showWindow();
        }
    }

    private void OnMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e) => Rebuild();

    private void OnInventoryChanged(object? sender, EventArgs e)
    {
        var inv = _controller.Inventory;
        string text = Loc.F("Tray.Tooltip", inv.ActiveCount, inv.Displays.Count);
        _icon.Text = text.Length > 63 ? text[..63] : text; // NotifyIcon limit
    }

    private void Notify(string message, bool isError)
    {
        _icon.BalloonTipTitle = AppInfo.Name;
        _icon.BalloonTipText = message.Length > 250 ? message[..250] + "…" : message;
        _icon.BalloonTipIcon = isError ? WinForms.ToolTipIcon.Warning : WinForms.ToolTipIcon.Info;
        _icon.ShowBalloonTip(4000);
    }

    private void Rebuild()
    {
        ClearMenu();
        bool busy = _controller.IsBusy;

        _menu.Items.Add(new WinForms.ToolStripMenuItem(Loc.T("Tray.Open"), null, (_, _) => _showWindow()) { Font = _boldFont });
        _menu.Items.Add(new WinForms.ToolStripSeparator());

        string? activeId = _controller.ActiveProfile?.Id;
        foreach (var p in _controller.Profiles)
        {
            string id = p.Id;
            string label = string.IsNullOrWhiteSpace(p.Hotkey) ? p.Name : $"{p.Name}\t{p.Hotkey}";
            _menu.Items.Add(new WinForms.ToolStripMenuItem(label, null, async (_, _) => await _ui.ApplyProfileAsync(id))
            {
                Enabled = !busy,
                Checked = p.Id == activeId,
            });
        }

        _menu.Items.Add(new WinForms.ToolStripSeparator());

        var displays = new WinForms.ToolStripMenuItem(Loc.T("Tray.Displays"));
        var inv = _controller.Inventory;
        for (int i = 0; i < inv.Displays.Count; i++)
        {
            var d = inv.Displays[i];
            string key = d.Key;
            bool on = d.IsActive;
            displays.DropDownItems.Add(new WinForms.ToolStripMenuItem($"{i + 1}. {d.FriendlyName}", null, async (_, _) => await _controller.SetDisplayEnabledAsync(key, !on))
            {
                Checked = on,
                Enabled = !busy && !(on && inv.ActiveCount <= 1),
                ToolTipText = Loc.T(on ? "Tray.ClickOff" : "Tray.ClickOn"),
            });
        }

        if (inv.Displays.Count == 0)
        {
            displays.DropDownItems.Add(new WinForms.ToolStripMenuItem(Loc.T("Tray.NoDisplays")) { Enabled = false });
        }

        _menu.Items.Add(displays);
        _menu.Items.Add(new WinForms.ToolStripMenuItem(Loc.T("Tray.TurnOnAll"), null, async (_, _) => await _controller.EnableAllAsync()) { Enabled = !busy });
        _menu.Items.Add(new WinForms.ToolStripMenuItem(Loc.T("Tray.Refresh"), null, async (_, _) => await _controller.RefreshAsync()));
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _menu.Items.Add(new WinForms.ToolStripMenuItem(Loc.T("Tray.Settings"), null, (_, _) => _showSettings()));
        _menu.Items.Add(new WinForms.ToolStripMenuItem(Loc.T("Tray.Exit"), null, (_, _) => _exit()));
    }

    /// <summary>ToolStripItemCollection.Clear() does not dispose items; do it explicitly.</summary>
    private void ClearMenu()
    {
        var old = _menu.Items.Cast<WinForms.ToolStripItem>().ToList();
        _menu.Items.Clear();
        foreach (var item in old)
        {
            item.Dispose();
        }
    }

    public void Dispose()
    {
        _controller.InventoryChanged -= OnInventoryChanged;
        _ui.NotificationSink = null;
        _menu.Opening -= OnMenuOpening;
        _icon.MouseClick -= OnIconClick;
        _icon.Visible = false;
        _icon.Dispose();
        ClearMenu();
        _menu.Dispose();
        _boldFont.Dispose();
        _iconImage.Dispose();
    }
}
