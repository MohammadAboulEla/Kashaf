using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Kashaf.Services;
using Drawing = System.Drawing;

namespace Kashaf.Views;

public partial class SelectionOverlayWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    private static readonly TimeSpan InitialDelayInterval = TimeSpan.FromMilliseconds(80);
    private static readonly TimeSpan ActivePollInterval = TimeSpan.FromMilliseconds(16);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint dwAffinity);

    private readonly DispatcherTimer _pollTimer;
    private Drawing.Point _startPoint;
    private int _minDragDistance = 15;

    public bool IsExcludedFromCapture { get; private set; }
    public Func<bool>? ValidateCapture { get; set; }

    public SelectionOverlayWindow()
    {
        InitializeComponent();

        _pollTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = ActivePollInterval
        };
        _pollTimer.Tick += OnPollTick;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        IsExcludedFromCapture = SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
    }

    public void BeginTracking(Drawing.Point startPoint, int minDragDistance)
    {
        _startPoint = startPoint;
        _minDragDistance = minDragDistance;
        _pollTimer.Interval = InitialDelayInterval;
        _pollTimer.Start();
    }

    public void StopTracking()
    {
        _pollTimer.Stop();
        Opacity = 0;
        if (IsVisible)
            Hide();
    }

    private void OnPollTick(object? sender, EventArgs e)
    {
        if (_pollTimer.Interval != ActivePollInterval)
            _pollTimer.Interval = ActivePollInterval;

        if (ValidateCapture is not null && !ValidateCapture())
        {
            StopTracking();
            return;
        }

        var current = GlobalHookService.GetPhysicalCursorPos();
        var dx = current.X - _startPoint.X;
        var dy = current.Y - _startPoint.Y;

        if (Math.Sqrt((double)dx * dx + (double)dy * dy) < _minDragDistance)
        {
            if (IsVisible)
            {
                Opacity = 0;
                Hide();
            }
            return;
        }

        var rect = ScreenCaptureService.ComputeCaptureRect(_startPoint, current);
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        var revealedNow = false;
        if (!IsVisible)
        {
            Opacity = 0;
            Show();
            revealedNow = true;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            SetWindowPos(
                hwnd,
                HWND_TOPMOST,
                rect.Left,
                rect.Top,
                rect.Width,
                rect.Height,
                SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }

        if (revealedNow)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_pollTimer.IsEnabled)
                    Opacity = 1;
            }, DispatcherPriority.Render);
        }
    }
}
