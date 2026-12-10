using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Kashaf.Models;
using Kashaf.Services;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace Kashaf.Views;

public partial class TranslationPopupWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;
    private const uint WDA_NONE = 0x00;
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint dwAffinity);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    private static readonly HashSet<string> RtlLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "ar", "he", "fa", "ur"
    };

    private readonly DispatcherTimer _autoHideTimer;
    private readonly DispatcherTimer _mouseAwayTimer;
    private int _durationSeconds = 6;
    private bool _autoHideOnMouseMove;
    private int _autoHideMouseDistance = 180;
    private bool _excludeFromCapture;
    private int _configuredMaxWidth = 420;
    private bool _coverSelectedArea;
    private Drawing.Point _cursorAtShow;
    private bool _mouseMovedSinceShow;
    private bool _hasResult;
    private Drawing.Point _lastAnchor;
    private Drawing.Point _startPoint;
    private Drawing.Point _endPoint;
    private Drawing.Rectangle _selectionRect;
    private PopupPositionOption _popupPosition = PopupPositionOption.EndPoint;

    public bool IsExcludedFromCapture { get; private set; }

    public event Action? RefreshRequested;
    public event Action? ListenOriginalRequested;
    public event Action? ListenTranslatedRequested;
    public event Action? Dismissed;

    public TranslationPopupWindow()
    {
        InitializeComponent();

        _mouseAwayTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        _mouseAwayTimer.Tick += OnMouseAwayTick;

        _autoHideTimer = new DispatcherTimer();
        _autoHideTimer.Tick += (_, _) => Dismiss();

        WidgetCard.RefreshClicked += () => RefreshRequested?.Invoke();
        WidgetCard.CloseClicked += Dismiss;
        WidgetCard.ListenOriginalRequested += () => ListenOriginalRequested?.Invoke();
        WidgetCard.ListenTranslatedRequested += () => ListenTranslatedRequested?.Invoke();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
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

    public void Dismiss()
    {
        _autoHideTimer.Stop();
        _mouseAwayTimer.Stop();
        WidgetCard.StopLoadingAnimation();
        if (IsVisible)
            Hide();
        Dismissed?.Invoke();
    }

    public void SetClickToSpeak(bool enabled) => WidgetCard.SetClickToSpeak(enabled);

    public void SetSpeakingState(bool isSpeaking) => WidgetCard.SetSpeakingState(isSpeaking);

    public void ConfigureAutoHideOnMouseMove(bool enabled, int distancePx)
    {
        _autoHideOnMouseMove = enabled;
        _autoHideMouseDistance = Math.Clamp(distancePx, 40, 800);
        if (!enabled)
            _mouseAwayTimer.Stop();
    }

    public void SetMaxWidth(int maxWidth)
    {
        _configuredMaxWidth = Math.Clamp(maxWidth, 240, 800);
        MaxWidth = _configuredMaxWidth;
    }

    public void SetCoverSelectedArea(bool cover)
    {
        _coverSelectedArea = cover;
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(MA_NOACTIVATE);
        }
        return IntPtr.Zero;
    }

    public void ApplyAppearance(WidgetAppearanceOptions options)
    {
        SetMaxWidth(options.MaxWidth);
        WidgetCard.ApplyAppearance(options);
    }

    public void ApplyAppearance(
        WidgetTheme theme,
        string fontFamily,
        int fontSize,
        string fontWeight,
        bool showOriginalText,
        bool showShadow,
        double lineHeightMultiplier = 1.35,
        PopupTextAlignmentOption textAlignment = PopupTextAlignmentOption.Auto)
    {
        WidgetCard.ApplyStyle(theme, fontFamily, fontSize, fontWeight, showOriginalText, showShadow, lineHeightMultiplier, textAlignment);
    }

    public void SetPlacement(
        Drawing.Point startPoint,
        Drawing.Point endPoint,
        Drawing.Rectangle selectionRect,
        PopupPositionOption position)
    {
        _startPoint = startPoint;
        _endPoint = endPoint;
        _selectionRect = selectionRect;
        _popupPosition = position;
    }

    public void ShowLoading(Drawing.Point physicalAnchor, string sourceText, int durationSeconds)
    {
        _durationSeconds = durationSeconds;
        _lastAnchor = physicalAnchor;
        _hasResult = false;

        WidgetCard.SetLoading(sourceText);

        _autoHideTimer.Stop();
        _mouseAwayTimer.Stop();
        PositionAndShow(physicalAnchor);
    }

    public void ShowResult(
        string sourceText,
        string translatedText,
        string targetLang,
        int durationSeconds,
        bool? detectedCentered = null,
        IReadOnlyList<StyledTextSegment>? segments = null)
    {
        _durationSeconds = durationSeconds;
        _hasResult = true;

        var isRtl = IsRtlLanguage(targetLang);
        WidgetCard.SetContent(sourceText, translatedText, isRtl, canRefresh: true, showClose: true, detectedCentered: detectedCentered, segments: segments);

        UpdateLayout();
        PositionAndShow(_lastAnchor);
        RestartAutoHide();
        StartMouseAwayWatch();
    }

    public void ShowError(Drawing.Point physicalAnchor, string sourceText, string errorMessage, int durationSeconds)
    {
        _durationSeconds = durationSeconds;
        _lastAnchor = physicalAnchor;
        _hasResult = false;

        WidgetCard.SetContent(sourceText, errorMessage, isRtl: false, canRefresh: true);

        UpdateLayout();
        PositionAndShow(physicalAnchor);
        RestartAutoHide();
        StartMouseAwayWatch();
    }

    private void PositionAndShow(Drawing.Point physicalAnchor)
    {
        if (!IsVisible)
            Show();

        UpdateLayout();

        var screen = Forms.Screen.FromPoint(physicalAnchor);
        var workArea = screen.WorkingArea;

        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            var m = source.CompositionTarget.TransformFromDevice;
            var startDip = m.Transform(new System.Windows.Point(_startPoint.X, _startPoint.Y));
            var endDip = m.Transform(new System.Windows.Point(_endPoint.X, _endPoint.Y));
            var selTopLeft = m.Transform(new System.Windows.Point(_selectionRect.Left, _selectionRect.Top));
            var selBottomRight = m.Transform(new System.Windows.Point(_selectionRect.Right, _selectionRect.Bottom));
            var selCenterX = (selTopLeft.X + selBottomRight.X) / 2.0;
            var selCenterY = (selTopLeft.Y + selBottomRight.Y) / 2.0;

            if (_coverSelectedArea)
            {
                var rawLeft = Math.Min(startDip.X, endDip.X);
                var rawTop = Math.Min(startDip.Y, endDip.Y);
                var rawWidthDip = Math.Max(1, Math.Abs(endDip.X - startDip.X));
                var rawHeightDip = Math.Max(1, Math.Abs(endDip.Y - startDip.Y));
                selCenterX = rawLeft + rawWidthDip / 2.0;
                selCenterY = rawTop + rawHeightDip / 2.0;

                WidgetCard.SetMinimumCardSize(rawWidthDip, rawHeightDip);
                var margin = WidgetCard.CardOuterMargin;
                MaxWidth = Math.Max(rawWidthDip, 140) + margin.Left + margin.Right;
                UpdateLayout();
            }
            else
            {
                WidgetCard.SetMinimumCardSize(0, 0);
                MaxWidth = _configuredMaxWidth;
                UpdateLayout();
            }

            var workTopLeft = m.Transform(new System.Windows.Point(workArea.Left, workArea.Top));
            var workBottomRight = m.Transform(new System.Windows.Point(workArea.Right, workArea.Bottom));

            double targetLeft;
            double targetTop;

            var effectivePosition = _coverSelectedArea
                ? PopupPositionOption.CenterOverSelection
                : _popupPosition;

            switch (effectivePosition)
            {
                case PopupPositionOption.TopRightAtEndPoint:
                    targetLeft = endDip.X - ActualWidth + 10;
                    targetTop = endDip.Y - 10;
                    break;
                case PopupPositionOption.TopRightAtStartPoint:
                    targetLeft = startDip.X - ActualWidth + 10;
                    targetTop = startDip.Y - 10;
                    break;
                case PopupPositionOption.StartPoint:
                    targetLeft = startDip.X + 12;
                    targetTop = startDip.Y + 14;
                    if (targetTop + ActualHeight > workBottomRight.Y)
                        targetTop = startDip.Y - ActualHeight - 10;
                    break;
                case PopupPositionOption.CenterOverSelection:
                    targetLeft = selCenterX - ActualWidth / 2.0;
                    targetTop = selCenterY - ActualHeight / 2.0;
                    break;
                case PopupPositionOption.AboveSelection:
                    targetLeft = selCenterX - ActualWidth / 2.0;
                    targetTop = selTopLeft.Y - ActualHeight + 6;
                    if (targetTop < workTopLeft.Y)
                        targetTop = selBottomRight.Y - 6;
                    break;
                case PopupPositionOption.BelowSelection:
                    targetLeft = selCenterX - ActualWidth / 2.0;
                    targetTop = selBottomRight.Y - 6;
                    if (targetTop + ActualHeight > workBottomRight.Y)
                        targetTop = selTopLeft.Y - ActualHeight + 6;
                    break;
                case PopupPositionOption.EndPoint:
                default:
                    targetLeft = endDip.X + 12;
                    targetTop = endDip.Y + 14;
                    if (targetTop + ActualHeight > workBottomRight.Y)
                        targetTop = endDip.Y - ActualHeight - 10;
                    break;
            }

            if (targetLeft + ActualWidth > workBottomRight.X)
                targetLeft = workBottomRight.X - ActualWidth;
            if (targetTop + ActualHeight > workBottomRight.Y)
                targetTop = workBottomRight.Y - ActualHeight;

            Left = Math.Max(workTopLeft.X, targetLeft);
            Top = Math.Max(workTopLeft.Y, targetTop);
        }
        else
        {
            Left = physicalAnchor.X + 12;
            Top = physicalAnchor.Y + 14;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private static bool IsRtlLanguage(string? lang)
    {
        if (string.IsNullOrWhiteSpace(lang))
            return false;

        var dashIdx = lang.IndexOf('-');
        var baseLang = dashIdx > 0 ? lang[..dashIdx] : lang;
        return RtlLanguages.Contains(baseLang);
    }

    private void RestartAutoHide()
    {
        _autoHideTimer.Stop();
        if (_durationSeconds > 0)
        {
            _autoHideTimer.Interval = TimeSpan.FromSeconds(_durationSeconds);
            _autoHideTimer.Start();
        }
    }

    private void StartMouseAwayWatch()
    {
        _mouseAwayTimer.Stop();
        if (!_autoHideOnMouseMove)
            return;

        _cursorAtShow = GlobalHookService.GetPhysicalCursorPos();
        _mouseMovedSinceShow = false;
        _mouseAwayTimer.Start();
    }

    private void OnMouseAwayTick(object? sender, EventArgs e)
    {
        if (!IsVisible)
        {
            _mouseAwayTimer.Stop();
            return;
        }

        var cursor = GlobalHookService.GetPhysicalCursorPos();
        if (!_mouseMovedSinceShow)
        {
            var dxStart = cursor.X - _cursorAtShow.X;
            var dyStart = cursor.Y - _cursorAtShow.Y;
            if (Math.Sqrt((double)dxStart * dxStart + (double)dyStart * dyStart) < 15)
                return;

            _mouseMovedSinceShow = true;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var wr))
            return;

        // Distance from cursor to the nearest edge of the popup rectangle (0 when inside).
        var dx = cursor.X < wr.Left ? wr.Left - cursor.X : (cursor.X > wr.Right ? cursor.X - wr.Right : 0);
        var dy = cursor.Y < wr.Top ? wr.Top - cursor.Y : (cursor.Y > wr.Bottom ? cursor.Y - wr.Bottom : 0);
        var dist = Math.Sqrt((double)dx * dx + (double)dy * dy);

        if (dist >= _autoHideMouseDistance)
            Dismiss();
    }

    private void OnWindowKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            Dismiss();
    }

    private void OnWindowMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _autoHideTimer.Stop();
    }

    private void OnWindowMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (IsVisible && _hasResult)
            RestartAutoHide();
    }
}
