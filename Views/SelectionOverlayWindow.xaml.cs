using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Kashaf.Models;
using Kashaf.Services;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Kashaf.Views;

public partial class SelectionOverlayWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint WDA_NONE = 0x00;
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    private static readonly TimeSpan ActivePollInterval = TimeSpan.FromMilliseconds(8);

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
    private bool _overlayPositioned;
    private bool _excludeFromCapture;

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
        ApplyDisplayAffinity(hwnd);
    }

    public void SetExcludeFromCapture(bool exclude)
    {
        _excludeFromCapture = exclude;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            ApplyDisplayAffinity(hwnd);
    }

    private void ApplyDisplayAffinity(IntPtr hwnd)
    {
        if (_excludeFromCapture)
        {
            IsExcludedFromCapture = SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
        }
        else
        {
            SetWindowDisplayAffinity(hwnd, WDA_NONE);
            IsExcludedFromCapture = false;
        }
    }

    public void ApplyStyle(SelectionStyle style)
    {
        SelectionBox.Fill = style.CreateFillBrush();
        SelectionBox.Stroke = style.CreateBorderBrush();
        SelectionBox.StrokeThickness = Math.Clamp(style.BorderThickness, 0, 6);
        var radius = Math.Clamp(style.CornerRadius, 0, 24);
        SelectionBox.RadiusX = radius;
        SelectionBox.RadiusY = radius;
        SelectionBox.StrokeDashArray = style.DashedBorder ? new DoubleCollection { 4, 3 } : null;
    }

    public void BeginTracking(Drawing.Point startPoint, int minDragDistance)
    {
        _startPoint = startPoint;
        _minDragDistance = minDragDistance;
        _overlayPositioned = false;
        SelectionBox.Visibility = Visibility.Collapsed;
        _pollTimer.Interval = ActivePollInterval;
        _pollTimer.Start();
    }

    public void StopTracking()
    {
        _pollTimer.Stop();
        _overlayPositioned = false;
        SelectionBox.Visibility = Visibility.Collapsed;
        if (IsVisible)
            Hide();
    }

    private void OnPollTick(object? sender, EventArgs e)
    {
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
            SelectionBox.Visibility = Visibility.Collapsed;
            return;
        }

        var vs = Forms.SystemInformation.VirtualScreen;
        var left = Math.Max(vs.Left, Math.Min(_startPoint.X, current.X));
        var top = Math.Max(vs.Top, Math.Min(_startPoint.Y, current.Y));
        var right = Math.Min(vs.Right, Math.Max(_startPoint.X, current.X));
        var bottom = Math.Min(vs.Bottom, Math.Max(_startPoint.Y, current.Y));

        if (right <= left && bottom <= top)
            return;

        if (!IsVisible)
            Show();

        if (!_overlayPositioned)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                SetWindowPos(
                    hwnd,
                    HWND_TOPMOST,
                    vs.Left,
                    vs.Top,
                    vs.Width,
                    vs.Height,
                    SWP_NOACTIVATE | SWP_SHOWWINDOW);
                _overlayPositioned = true;
            }
        }

        var topLeft = PointFromScreen(new System.Windows.Point(left, top));
        var bottomRight = PointFromScreen(new System.Windows.Point(right, bottom));

        Canvas.SetLeft(SelectionBox, topLeft.X);
        Canvas.SetTop(SelectionBox, topLeft.Y);
        SelectionBox.Width = Math.Max(2, bottomRight.X - topLeft.X);
        SelectionBox.Height = Math.Max(2, bottomRight.Y - topLeft.Y);

        if (SelectionBox.Visibility != Visibility.Visible)
            SelectionBox.Visibility = Visibility.Visible;
    }
}
