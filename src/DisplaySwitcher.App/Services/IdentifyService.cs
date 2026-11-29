using DisplaySwitcher.App.Views;
using DisplaySwitcher.Core.Models;

namespace DisplaySwitcher.App.Services;

/// <summary>Shows a large number on every active display, matching the numbers used in the app.</summary>
public static class IdentifyService
{
    private static readonly List<IdentifyWindow> Open = [];

    public static void Show(DisplayInventory inventory, string? onlyKey = null)
    {
        foreach (var w in Open.ToList())
        {
            w.Close();
        }

        Open.Clear();
        for (int i = 0; i < inventory.Displays.Count; i++)
        {
            var d = inventory.Displays[i];
            if (d.CurrentMode is null || (onlyKey is not null && d.Key != onlyKey))
            {
                continue;
            }

            var window = new IdentifyWindow(i + 1, d);
            window.Closed += (_, _) => Open.Remove(window);
            Open.Add(window);
            window.Show();
        }
    }
}
