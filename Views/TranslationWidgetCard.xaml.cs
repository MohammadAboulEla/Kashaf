using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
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
    private bool _showActionButtons = true;

    public event Action? RefreshClicked;
    public event Action? CloseClicked;

    public TranslationWidgetCard()
    {
        InitializeComponent();
        CardBorder.Effect = _shadowEffect;
    }

    public void ApplyStyle(
        WidgetTheme theme,
        string fontFamily,
        int fontSize,
        string fontWeight,
        bool showOriginalText,
        bool showShadow)
    {
        CardBorder.Background = ParseBrush(theme.Background, WpfBrushes.Black);
        CardBorder.BorderBrush = ParseBrush(theme.BorderBrush, WpfBrushes.Gray);
        CardBorder.BorderThickness = new Thickness(theme.BorderThickness);
        CardBorder.CornerRadius = new CornerRadius(theme.CornerRadius);
        CardBorder.Padding = ParseThickness(theme.Padding, new Thickness(14, 10, 14, 10));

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
        RefreshButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;
        CloseButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;
        SourceTextBlock.Margin = _showActionButtons ? new Thickness(0, 0, 10, 0) : new Thickness(0);
        SourceTextBlock.TextAlignment = _showActionButtons ? TextAlignment.Left : TextAlignment.Center;
        SourceTextBlock.HorizontalAlignment = _showActionButtons ? System.Windows.HorizontalAlignment.Stretch : System.Windows.HorizontalAlignment.Center;
        TranslatedTextBlock.TextAlignment = _showActionButtons ? TextAlignment.Left : TextAlignment.Center;
        TranslatedTextBlock.HorizontalAlignment = _showActionButtons ? System.Windows.HorizontalAlignment.Stretch : System.Windows.HorizontalAlignment.Center;
        HeaderGrid.Visibility = (showOriginalText || _showActionButtons) ? Visibility.Visible : Visibility.Collapsed;
        HeaderGrid.Margin = showOriginalText ? new Thickness(0, 0, 0, 6) : new Thickness(0, 0, 0, 2);

        TranslatedTextBlock.Foreground = ParseBrush(theme.TranslationForeground, WpfBrushes.White);

        var buttonFg = ParseBrush(theme.ButtonForeground, WpfBrushes.White);
        var buttonBg = ParseBrush(theme.ButtonBackground, WpfBrushes.Transparent);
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
        TranslatedTextBlock.LineHeight = double.NaN;
        TranslatedTextBlock.Padding = (!showOriginalText && !_showActionButtons)
            ? new Thickness(0, 2, 0, 0)
            : new Thickness(0);
    }

    public void SetContent(string sourceText, string translatedText, bool isRtl, bool canRefresh, bool showClose = true)
    {
        SourceTextBlock.Text = sourceText;
        TranslatedTextBlock.FlowDirection = isRtl ? WpfFlowDirection.RightToLeft : WpfFlowDirection.LeftToRight;
        TranslatedTextBlock.Text = translatedText;

        RefreshButton.IsEnabled = canRefresh;
        RefreshButton.Opacity = canRefresh ? 1.0 : 0.45;
        RefreshButton.Visibility = _showActionButtons ? Visibility.Visible : Visibility.Collapsed;
        CloseButton.Visibility = (_showActionButtons && showClose) ? Visibility.Visible : Visibility.Collapsed;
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
