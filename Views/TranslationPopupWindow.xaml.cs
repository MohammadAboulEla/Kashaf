using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using WpfClipboard = System.Windows.Clipboard;
using WpfFlowDirection = System.Windows.FlowDirection;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace Ocri.Views;

public partial class TranslationPopupWindow : Window
{
    private static readonly HashSet<string> RtlLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "ar", "he", "fa", "ur"
    };

    private readonly DispatcherTimer _autoHideTimer;
    private int _durationSeconds = 6;
    private string _currentTranslation = string.Empty;
    private Drawing.Point _lastAnchor;

    public TranslationPopupWindow()
    {
        InitializeComponent();

        _autoHideTimer = new DispatcherTimer();
        _autoHideTimer.Tick += (_, _) =>
        {
            _autoHideTimer.Stop();
            Hide();
        };
    }

    public void ShowLoading(Drawing.Point physicalAnchor, string sourceText, int durationSeconds)
    {
        _durationSeconds = durationSeconds;
        _lastAnchor = physicalAnchor;
        _currentTranslation = string.Empty;

        SourceTextBlock.Text = sourceText;
        TranslatedTextBlock.FlowDirection = WpfFlowDirection.LeftToRight;
        TranslatedTextBlock.Text = "Translating...";
        CopyButton.IsEnabled = false;
        CopyButton.Content = "Copy";

        _autoHideTimer.Stop();
        PositionAndShow(physicalAnchor);
    }

    public void ShowResult(string sourceText, string translatedText, string targetLang, int durationSeconds)
    {
        _durationSeconds = durationSeconds;
        _currentTranslation = translatedText;

        SourceTextBlock.Text = sourceText;
        TranslatedTextBlock.FlowDirection = RtlLanguages.Contains(targetLang)
            ? WpfFlowDirection.RightToLeft
            : WpfFlowDirection.LeftToRight;
        TranslatedTextBlock.Text = translatedText;
        CopyButton.IsEnabled = !string.IsNullOrWhiteSpace(translatedText);
        CopyButton.Content = "Copy";

        UpdateLayout();
        PositionAndShow(_lastAnchor);
        RestartAutoHide();
    }

    public void ShowError(Drawing.Point physicalAnchor, string sourceText, string errorMessage, int durationSeconds)
    {
        _durationSeconds = durationSeconds;
        _lastAnchor = physicalAnchor;
        _currentTranslation = string.Empty;

        SourceTextBlock.Text = sourceText;
        TranslatedTextBlock.FlowDirection = WpfFlowDirection.LeftToRight;
        TranslatedTextBlock.Text = errorMessage;
        CopyButton.IsEnabled = false;
        CopyButton.Content = "Copy";

        UpdateLayout();
        PositionAndShow(physicalAnchor);
        RestartAutoHide();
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
            var anchorDip = m.Transform(new System.Windows.Point(physicalAnchor.X, physicalAnchor.Y));
            var workTopLeft = m.Transform(new System.Windows.Point(workArea.Left, workArea.Top));
            var workBottomRight = m.Transform(new System.Windows.Point(workArea.Right, workArea.Bottom));

            var targetLeft = anchorDip.X + 12;
            var targetTop = anchorDip.Y + 14;

            if (targetLeft + ActualWidth > workBottomRight.X)
                targetLeft = workBottomRight.X - ActualWidth;
            if (targetTop + ActualHeight > workBottomRight.Y)
                targetTop = anchorDip.Y - ActualHeight - 10;

            Left = Math.Max(workTopLeft.X, targetLeft);
            Top = Math.Max(workTopLeft.Y, targetTop);
        }
        else
        {
            Left = physicalAnchor.X + 12;
            Top = physicalAnchor.Y + 14;
        }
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

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_currentTranslation))
        {
            WpfClipboard.SetText(_currentTranslation);
            CopyButton.Content = "Copied";
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        _autoHideTimer.Stop();
        Hide();
    }

    private void OnWindowKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _autoHideTimer.Stop();
            Hide();
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        _autoHideTimer.Stop();
        Hide();
    }

    private void OnWindowMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _autoHideTimer.Stop();
    }

    private void OnWindowMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (IsVisible && !string.IsNullOrEmpty(_currentTranslation))
            RestartAutoHide();
    }
}
