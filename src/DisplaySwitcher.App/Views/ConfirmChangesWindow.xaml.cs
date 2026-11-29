using System.Windows;
using System.Windows.Threading;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.Core.Localization;

namespace DisplaySwitcher.App.Views;

/// <summary>
/// Shown on the (new) main display after a risky change. If the user does not answer
/// before the countdown ends (for example because the new display is actually dark),
/// the previous configuration is restored.
/// </summary>
public partial class ConfirmChangesWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly TaskCompletionSource<bool> _result = new();
    private int _remaining;

    public ConfirmChangesWindow(string description, int timeoutSeconds)
    {
        InitializeComponent();
        DescriptionText.Text = description;
        _remaining = timeoutSeconds;
        UpdateCountdown();
        _timer.Tick += (_, _) =>
        {
            _remaining--;
            UpdateCountdown();
            if (_remaining <= 0)
            {
                Finish(false);
            }
        };
        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this);
        Loaded += (_, _) =>
        {
            // Centre on the primary display's work area (the main display after the change).
            var area = SystemParameters.WorkArea;
            Left = area.Left + ((area.Width - ActualWidth) / 2);
            Top = area.Top + ((area.Height - ActualHeight) / 2);
            Activate();
            KeepButton.Focus();
        };
        Closed += (_, _) => Finish(false);
    }

    public Task<bool> AskAsync()
    {
        Show();
        _timer.Start();
        return _result.Task;
    }

    private void UpdateCountdown() =>
        CountdownText.Text = Loc.F("Confirm.Countdown", _remaining);

    private void OnKeep(object sender, RoutedEventArgs e) => Finish(true);

    private void OnRevert(object sender, RoutedEventArgs e) => Finish(false);

    private void Finish(bool keep)
    {
        _timer.Stop();
        if (_result.TrySetResult(keep) && IsLoaded)
        {
            Close();
        }
    }
}
