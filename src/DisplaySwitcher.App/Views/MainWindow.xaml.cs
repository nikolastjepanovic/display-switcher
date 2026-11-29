using System.ComponentModel;
using System.Windows;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.App.ViewModels;

namespace DisplaySwitcher.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this);
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is INotifyPropertyChanged old)
            {
                old.PropertyChanged -= OnViewModelChanged;
            }

            if (e.NewValue is INotifyPropertyChanged vm)
            {
                vm.PropertyChanged += OnViewModelChanged;
            }
        };
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentPage))
        {
            PageScroller.ScrollToTop();
        }

        if (e.PropertyName == nameof(MainViewModel.StatusIsError) && sender is MainViewModel vm)
        {
            StatusIcon.Text = vm.StatusIsError ? "" : "";
            StatusIcon.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, vm.StatusIsError ? "ErrorBrush" : "SuccessBrush");
        }
    }
}
