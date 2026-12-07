using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Kashaf.Views;

public partial class WindowTitleBar : System.Windows.Controls.UserControl
{
    private Window? _hostWindow;

    public WindowTitleBar()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null)
            return;

        if (_hostWindow is not null)
            _hostWindow.StateChanged -= OnHostWindowStateChanged;

        _hostWindow = window;
        _hostWindow.StateChanged += OnHostWindowStateChanged;
        UpdateButtonVisibility();
        UpdateMaximizeGlyph();

        if (_hostWindow.SizeToContent != SizeToContent.Manual)
        {
            var host = _hostWindow;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                if (VisualTreeHelper.GetChild(host, 0) is FrameworkElement root &&
                    root.ActualWidth > 0 && root.ActualHeight > 0)
                {
                    host.SizeToContent = SizeToContent.Manual;
                    host.Width = root.ActualWidth;
                    host.Height = root.ActualHeight;
                }
            });
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is not null)
            _hostWindow.StateChanged -= OnHostWindowStateChanged;
    }

    private void OnHostWindowStateChanged(object? sender, EventArgs e)
    {
        UpdateMaximizeGlyph();
    }

    private void UpdateButtonVisibility()
    {
        if (_hostWindow is null)
            return;

        switch (_hostWindow.ResizeMode)
        {
            case ResizeMode.NoResize:
                MinimizeButton.Visibility = Visibility.Collapsed;
                MaximizeButton.Visibility = Visibility.Collapsed;
                break;
            case ResizeMode.CanMinimize:
                MinimizeButton.Visibility = Visibility.Visible;
                MaximizeButton.Visibility = Visibility.Collapsed;
                break;
            default:
                MinimizeButton.Visibility = Visibility.Visible;
                MaximizeButton.Visibility = Visibility.Visible;
                break;
        }
    }

    private void UpdateMaximizeGlyph()
    {
        if (_hostWindow?.WindowState == WindowState.Maximized)
        {
            MaximizeButton.Content = "\uE923";
            MaximizeButton.ToolTip = "Restore";
        }
        else
        {
            MaximizeButton.Content = "\uE922";
            MaximizeButton.ToolTip = "Maximize";
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is not null)
            SystemCommands.MinimizeWindow(_hostWindow);
    }

    private void OnMaximizeClick(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is null)
            return;

        if (_hostWindow.WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(_hostWindow);
        else
            SystemCommands.MaximizeWindow(_hostWindow);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is not null)
            SystemCommands.CloseWindow(_hostWindow);
    }
}
