using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Ocri.Services;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Ocri.Views;

public partial class SelectionOverlayWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    private readonly DispatcherTimer _pollTimer;
    private Drawing.Point _startPoint;
    private int _minDragDistance = 15;

    public SelectionOverlayWindow()
    {
        InitializeComponent();

        _pollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _pollTimer.Tick += OnPollTick;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
    }

    public void BeginTracking(Drawing.Point startPoint, int minDragDistance)
    {
        _startPoint = startPoint;
        _minDragDistance = minDragDistance;
        SelectionBox.Visibility = Visibility.Collapsed;

        // Show hidden/collapsed first so PresentationSource is available for DPI conversion.
        if (!IsVisible)
            Show();

        PositionOverVirtualScreen();
        _pollTimer.Start();
    }

    public void StopTracking()
    {
        _pollTimer.Stop();
        SelectionBox.Visibility = Visibility.Collapsed;
        if (IsVisible)
            Hide();
    }

    private void PositionOverVirtualScreen()
    {
        var vs = Forms.SystemInformation.VirtualScreen;
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            var m = source.CompositionTarget.TransformFromDevice;
            var topLeft = m.Transform(new System.Windows.Point(vs.Left, vs.Top));
            var bottomRight = m.Transform(new System.Windows.Point(vs.Right, vs.Bottom));
            Left = topLeft.X;
            Top = topLeft.Y;
            Width = bottomRight.X - topLeft.X;
            Height = bottomRight.Y - topLeft.Y;
        }
        else
        {
            Left = vs.Left;
            Top = vs.Top;
            Width = vs.Width;
            Height = vs.Height;
        }
    }

    private void OnPollTick(object? sender, EventArgs e)
    {
        var current = GlobalHookService.GetPhysicalCursorPos();
        var dx = current.X - _startPoint.X;
        var dy = current.Y - _startPoint.Y;

        if (Math.Sqrt((double)dx * dx + (double)dy * dy) < _minDragDistance)
        {
            SelectionBox.Visibility = Visibility.Collapsed;
            return;
        }

        var rect = ScreenCaptureService.ComputeCaptureRect(_startPoint, current);
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            var m = source.CompositionTarget.TransformFromDevice;
            var topLeft = m.Transform(new System.Windows.Point(rect.Left, rect.Top));
            var bottomRight = m.Transform(new System.Windows.Point(rect.Right, rect.Bottom));

            Canvas.SetLeft(SelectionBox, topLeft.X - Left);
            Canvas.SetTop(SelectionBox, topLeft.Y - Top);
            SelectionBox.Width = Math.Max(1, bottomRight.X - topLeft.X);
            SelectionBox.Height = Math.Max(1, bottomRight.Y - topLeft.Y);
        }
        else
        {
            Canvas.SetLeft(SelectionBox, rect.Left - Left);
            Canvas.SetTop(SelectionBox, rect.Top - Top);
            SelectionBox.Width = rect.Width;
            SelectionBox.Height = rect.Height;
        }

        SelectionBox.Visibility = Visibility.Visible;
    }
}
