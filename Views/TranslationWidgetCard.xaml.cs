using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Kashaf.Models;
using Kashaf.Services;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfFlowDirection = System.Windows.FlowDirection;
using WpfFontWeight = System.Windows.FontWeight;
using WpfUserControl = System.Windows.Controls.UserControl;

namespace Kashaf.Views;

public partial class TranslationWidgetCard : WpfUserControl
{
    private static readonly BrushConverter BrushConv = new();
    private static readonly ThicknessConverter ThicknessConv = new();
    private static readonly FontWeightConverter WeightConv = new();

    private readonly DropShadowEffect _shadowEffect = new()
    {
        ShadowDepth = 4,
        Color = WpfColor.FromRgb(0, 0, 0)
    };
    private readonly Storyboard? _loadingStoryboard;
    private bool _showActionButtons = true;
    private bool _canSpeak;
    private bool _clickToSpeak = true;
    private Thickness _configuredPadding = new(14, 10, 14, 10);
    private PopupTextAlignmentOption _textAlignment = PopupTextAlignmentOption.Auto;
    private bool _lastIsRtl;
    private bool? _detectedCentered;

    public event Action? RefreshClicked;
    public event Action? CloseClicked;
    public event Action? ListenOriginalRequested;
    public event Action? ListenTranslatedRequested;

    public TranslationWidgetCard()
    {
        InitializeComponent();
        CardBorder.Effect = _shadowEffect;
        _loadingStoryboard = TryFindResource("TypingDotsStoryboard") as Storyboard;
    }

    public void ApplyAppearance(WidgetAppearanceOptions options)
    {
        ApplyStyle(
            options.Theme,
            options.FontFamily,
            options.FontSize,
            options.FontWeight,
            options.ShowOriginalText,
            options.ShowShadow,
            options.LineHeightMultiplier,
            options.TextAlignment);
    }

    public void ApplyStyle(
        WidgetTheme theme,
        string fontFamily,
        int fontSize,
        string fontWeight,
        bool showOriginalText,
        bool showShadow,
        double lineHeightMultiplier = 1.35,
        PopupTextAlignmentOption textAlignment = PopupTextAlignmentOption.Auto)
    {
        CardBorder.Background = ParseBrush(theme.Background, WpfBrushes.Black);
        CardBorder.BorderBrush = ParseBrush(theme.BorderBrush, WpfBrushes.Gray);
        CardBorder.BorderThickness = new Thickness(theme.BorderThickness);
        CardBorder.CornerRadius = new CornerRadius(theme.CornerRadius);
        _configuredPadding = ParseThickness(theme.Padding, new Thickness(14, 10, 14, 10));
        CardBorder.Padding = _configuredPadding;

        if (showShadow)
        {
            _shadowEffect.Opacity = theme.ShadowOpacity;
            _shadowEffect.BlurRadius = theme.ShadowBlur;
            CardBorder.Effect = _shadowEffect;
            CardBorder.Margin = new Thickness(Math.Ceiling(theme.ShadowBlur + _shadowEffect.ShadowDepth));
        }
        else
        {
            CardBorder.Effect = null;
            CardBorder.Margin = new Thickness(0);
        }

        if (!string.IsNullOrWhiteSpace(theme.AccentBarBrush))
        {
            AccentBar.Background = ParseBrush(theme.AccentBarBrush, WpfBrushes.DeepSkyBlue);
            AccentBar.Visibility = Visibility.Visible;
        }
        else
        {
            AccentBar.Visibility = Visibility.Collapsed;
        }

        SourceTextBlock.Foreground = ParseBrush(theme.SourceForeground, WpfBrushes.LightGray);
        SourceTextBlock.Visibility = showOriginalText ? Visibility.Visible : Visibility.Collapsed;

        _showActionButtons = theme.ShowActionButtons;
        _textAlignment = textAlignment;
        ListenButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;
        RefreshButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;
        CloseButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;
        SourceTextBlock.Margin = _showActionButtons ? new Thickness(0, 0, 10, 0) : new Thickness(0);
        ApplyTextAlignment(_lastIsRtl);
        HeaderGrid.Visibility = (showOriginalText || _showActionButtons) ? Visibility.Visible : Visibility.Collapsed;
        HeaderGrid.Margin = HeaderGrid.Visibility == Visibility.Visible ? new Thickness(0, 0, 0, 6) : new Thickness(0);

        TranslatedTextBlock.Foreground = ParseBrush(theme.TranslationForeground, WpfBrushes.White);
        LoadingDot1.Fill = LoadingDot2.Fill = LoadingDot3.Fill = TranslatedTextBlock.Foreground;

        var buttonFg = ParseBrush(theme.ButtonForeground, WpfBrushes.White);
        var buttonBg = ParseBrush(theme.ButtonBackground, WpfBrushes.Transparent);
        ListenButton.Foreground = buttonFg;
        ListenButton.Background = buttonBg;
        RefreshButton.Foreground = buttonFg;
        RefreshButton.Background = buttonBg;
        CloseButton.Foreground = buttonFg;

        var fgRgb = buttonFg is SolidColorBrush solid ? solid.Color : WpfColor.FromRgb(0xFF, 0xFF, 0xFF);
        var hoverBrush = new SolidColorBrush(WpfColor.FromArgb(0x34, fgRgb.R, fgRgb.G, fgRgb.B));
        hoverBrush.Freeze();
        var pressedBrush = new SolidColorBrush(WpfColor.FromArgb(0x52, fgRgb.R, fgRgb.G, fgRgb.B));
        pressedBrush.Freeze();
        Resources["CardButtonHoverBrush"] = hoverBrush;
        Resources["CardButtonPressedBrush"] = pressedBrush;

        var clampedSize = Math.Clamp(fontSize, 10, 36);
        TranslatedTextBlock.FontFamily = GoogleFontService.ResolveFontFamily(fontFamily);
        TranslatedTextBlock.FontSize = clampedSize;
        TranslatedTextBlock.FontWeight = ParseFontWeight(fontWeight);
        var lineHeight = Math.Round(clampedSize * Math.Clamp(lineHeightMultiplier, 1.0, 2.2));
        TranslatedTextBlock.LineHeight = lineHeight;
        var topCompensation = Math.Round(Math.Max(0, lineHeight - clampedSize) * 0.5);
        TranslatedTextBlock.Margin = new Thickness(0, -topCompensation, 0, 0);
        TranslatedTextBlock.Padding = new Thickness(0);

        var dotSize = Math.Clamp(Math.Round(clampedSize * 0.38), 5, 11);
        var dotGap = Math.Round(dotSize * 0.7);
        LoadingDot1.Width = LoadingDot1.Height = dotSize;
        LoadingDot2.Width = LoadingDot2.Height = dotSize;
        LoadingDot3.Width = LoadingDot3.Height = dotSize;
        LoadingDot1.Margin = new Thickness(0, 0, dotGap, 0);
        LoadingDot2.Margin = new Thickness(0, 0, dotGap, 0);
    }

    public Thickness CardOuterMargin => CardBorder.Margin;

    public void SetMinimumCardSize(double minWidth, double minHeight)
    {
        var isCover = minWidth > 0 || minHeight > 0;
        CardBorder.Width = double.NaN;
        CardBorder.MinWidth = isCover ? minWidth : 0;
        CardBorder.MinHeight = isCover ? minHeight : 0;
        CardBorder.Padding = _configuredPadding;
        ContentGrid.VerticalAlignment = VerticalAlignment.Stretch;
    }

    public void SetClickToSpeak(bool enabled)
    {
        _clickToSpeak = enabled;
        CardBorder.Cursor = enabled ? System.Windows.Input.Cursors.Hand : null;
    }

    public void SetSpeakingState(bool isSpeaking)
    {
        ListenGlyph.Text = isSpeaking ? "\uE74F" : "\uE767";
        ListenButton.ToolTip = isSpeaking ? "Stop speaking" : "Listen (Original)";
    }

    public void SetLoading(string sourceText, bool showClose = true)
    {
        _canSpeak = false;
        SourceTextBlock.Text = sourceText;
        TranslatedTextBlock.Inlines.Clear();
        TranslatedTextBlock.Text = string.Empty;
        TranslatedTextBlock.Visibility = Visibility.Collapsed;
        LoadingDotsPanel.Visibility = Visibility.Visible;

        ListenButton.IsEnabled = false;
        ListenButton.Opacity = 0.45;
        ListenButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;
        SetSpeakingState(false);

        RefreshButton.IsEnabled = false;
        RefreshButton.Opacity = 0.45;
        RefreshButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;
        CloseButton.Visibility = (_showActionButtons && showClose) ? Visibility.Visible : Visibility.Collapsed;

        _loadingStoryboard?.Begin(this, isControllable: true);
    }

    public void StopLoadingAnimation()
    {
        _loadingStoryboard?.Stop(this);
        LoadingDotsPanel.Visibility = Visibility.Collapsed;
        TranslatedTextBlock.Visibility = Visibility.Visible;
    }

    public void SetContent(
        string sourceText,
        string translatedText,
        bool isRtl,
        bool canRefresh,
        bool showClose = true,
        bool? detectedCentered = null,
        IReadOnlyList<StyledTextSegment>? segments = null)
    {
        StopLoadingAnimation();
        _lastIsRtl = isRtl;
        _detectedCentered = detectedCentered;
        SourceTextBlock.Text = sourceText;
        TranslatedTextBlock.FlowDirection = isRtl ? WpfFlowDirection.RightToLeft : WpfFlowDirection.LeftToRight;

        if (segments is { Count: > 0 } && segments.Any(s => !string.IsNullOrEmpty(s.ColorHex)))
        {
            TranslatedTextBlock.Inlines.Clear();
            var defaultFg = TranslatedTextBlock.Foreground;
            for (var i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                var segText = seg.Text;
                if (isRtl && i == segments.Count - 1)
                    segText = AnchorRtlLines(segText);

                var run = new Run(segText);
                if (!string.IsNullOrEmpty(seg.ColorHex))
                    run.Foreground = ParseBrush(seg.ColorHex, defaultFg);

                TranslatedTextBlock.Inlines.Add(run);
            }
        }
        else
        {
            TranslatedTextBlock.Inlines.Clear();
            TranslatedTextBlock.Text = isRtl ? AnchorRtlLines(translatedText) : translatedText;
        }

        ApplyTextAlignment(isRtl);

        _canSpeak = canRefresh;
        ListenButton.IsEnabled = canRefresh;
        ListenButton.Opacity = canRefresh ? 1.0 : 0.45;
        ListenButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;

        RefreshButton.IsEnabled = canRefresh;
        RefreshButton.Opacity = canRefresh ? 1.0 : 0.45;
        RefreshButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;
        CloseButton.Visibility = (_showActionButtons && showClose) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnListenMouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (ListenButton.IsEnabled)
            ListenOriginalRequested?.Invoke();
    }

    private void OnCardLeftMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_clickToSpeak && _canSpeak)
        {
            e.Handled = true;
            ListenOriginalRequested?.Invoke();
        }
    }

    private void OnCardRightMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_clickToSpeak && _canSpeak)
        {
            e.Handled = true;
            ListenTranslatedRequested?.Invoke();
        }
    }

    private void OnRefreshMouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (RefreshButton.IsEnabled)
            RefreshClicked?.Invoke();
    }

    private void OnCloseMouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        CloseClicked?.Invoke();
    }

    private void ApplyTextAlignment(bool isRtl)
    {
        var translatedAlign = _textAlignment switch
        {
            PopupTextAlignmentOption.Smart => _detectedCentered == true ? TextAlignment.Center : TextAlignment.Left,
            PopupTextAlignmentOption.Center => TextAlignment.Center,
            PopupTextAlignmentOption.Justify => TextAlignment.Justify,
            // In WPF, TextAlignment.Left/Right are relative to FlowDirection, so Left in RTL is visually right-aligned.
            PopupTextAlignmentOption.Right => isRtl ? TextAlignment.Left : TextAlignment.Right,
            _ => _showActionButtons ? TextAlignment.Left : TextAlignment.Center
        };

        TranslatedTextBlock.TextAlignment = translatedAlign;
        TranslatedTextBlock.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;

        SourceTextBlock.TextAlignment = _textAlignment switch
        {
            PopupTextAlignmentOption.Center => TextAlignment.Center,
            PopupTextAlignmentOption.Right => TextAlignment.Right,
            _ => _showActionButtons ? TextAlignment.Left : TextAlignment.Center
        };
        SourceTextBlock.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
    }

    private static string AnchorRtlLines(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        const char rlm = '\u200F';
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (line.Length > 0 && line[^1] != rlm)
                lines[i] = line + rlm;
        }
        return string.Join("\n", lines);
    }

    private static WpfFontWeight ParseFontWeight(string? weight)
    {
        if (!string.IsNullOrWhiteSpace(weight))
        {
            try
            {
                if (WeightConv.ConvertFromString(weight) is WpfFontWeight parsed)
                    return parsed;
            }
            catch
            {
            }
        }
        return FontWeights.Medium;
    }

    private static WpfBrush ParseBrush(string value, WpfBrush fallback)
    {
        try
        {
            if (BrushConv.ConvertFromString(value) is WpfBrush brush)
            {
                if (brush.CanFreeze)
                    brush.Freeze();
                return brush;
            }
        }
        catch
        {
        }
        return fallback;
    }

    private static Thickness ParseThickness(string value, Thickness fallback)
    {
        try
        {
            if (ThicknessConv.ConvertFromString(value) is Thickness thickness)
                return thickness;
        }
        catch
        {
        }
        return fallback;
    }
}
