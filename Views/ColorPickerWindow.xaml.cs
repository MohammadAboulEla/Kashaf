using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace Kashaf.Views;

public partial class ColorPickerWindow : Window
{
    private static readonly string[] QuickSwatches =
    [
        "#FFFFFF", "#E4E6EB", "#9EA4B0", "#202225", "#0D1117", "#DFC07E", "#715A39", "#7A6855",
        "#0078D4", "#00D4FF", "#34D399", "#F59E0B", "#EF4444", "#A855F7", "#EC4899", "#10B981"
    ];

    private double _hue;
    private double _saturation;
    private double _value;
    private bool _isUpdatingUi;
    private bool _isDraggingSv;
    private bool _isDraggingHue;

    public WpfColor SelectedColor { get; private set; }

    public ColorPickerWindow(WpfColor initialColor)
    {
        InitializeComponent();

        SelectedColor = WpfColor.FromRgb(initialColor.R, initialColor.G, initialColor.B);
        OldColorPreview.Background = new SolidColorBrush(SelectedColor);
        (_hue, _saturation, _value) = RgbToHsv(SelectedColor);

        BuildQuickSwatches();
        Loaded += (_, _) => UpdateAllUi();
    }

    private void BuildQuickSwatches()
    {
        foreach (var hex in QuickSwatches)
        {
            var c = (WpfColor)WpfColorConverter.ConvertFromString(hex);
            var btn = new WpfButton
            {
                Height = 22,
                Margin = new Thickness(2),
                Background = new SolidColorBrush(c),
                BorderBrush = new SolidColorBrush(WpfColor.FromArgb(0x44, 0x80, 0x80, 0x80)),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = false,
                Tag = c
            };
            btn.Click += OnSwatchClick;
            SwatchesGrid.Children.Add(btn);
        }
    }

    private void OnSwatchClick(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton { Tag: WpfColor c })
        {
            (_hue, _saturation, _value) = RgbToHsv(c);
            UpdateAllUi();
        }
    }

    private void OnSvMouseDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingSv = true;
        SvCanvas.CaptureMouse();
        UpdateSvFromPoint(e.GetPosition(SvCanvas));
    }

    private void OnSvMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (_isDraggingSv)
            UpdateSvFromPoint(e.GetPosition(SvCanvas));
    }

    private void OnSvMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingSv)
        {
            _isDraggingSv = false;
            SvCanvas.ReleaseMouseCapture();
        }
    }

    private void UpdateSvFromPoint(System.Windows.Point pt)
    {
        var w = Math.Max(1, SvCanvas.ActualWidth);
        var h = Math.Max(1, SvCanvas.ActualHeight);
        _saturation = Math.Clamp(pt.X / w, 0.0, 1.0);
        _value = Math.Clamp(1.0 - pt.Y / h, 0.0, 1.0);
        UpdateAllUi();
    }

    private void OnHueMouseDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingHue = true;
        HueCanvas.CaptureMouse();
        UpdateHueFromPoint(e.GetPosition(HueCanvas));
    }

    private void OnHueMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (_isDraggingHue)
            UpdateHueFromPoint(e.GetPosition(HueCanvas));
    }

    private void OnHueMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingHue)
        {
            _isDraggingHue = false;
            HueCanvas.ReleaseMouseCapture();
        }
    }

    private void UpdateHueFromPoint(System.Windows.Point pt)
    {
        var w = Math.Max(1, HueCanvas.ActualWidth);
        _hue = Math.Clamp(pt.X / w, 0.0, 1.0) * 360.0;
        UpdateAllUi();
    }

    private void OnHexTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingUi)
            return;

        var raw = HexBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
            return;
        if (!raw.StartsWith('#'))
            raw = "#" + raw;

        if (raw.Length == 7 &&
            byte.TryParse(raw.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) &&
            byte.TryParse(raw.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) &&
            byte.TryParse(raw.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            (_hue, _saturation, _value) = RgbToHsv(WpfColor.FromRgb(r, g, b));
            UpdateAllUi(skipHex: true);
        }
    }

    private void OnRgbTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingUi)
            return;

        if (byte.TryParse(RBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var r) &&
            byte.TryParse(GBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var g) &&
            byte.TryParse(BBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var b))
        {
            (_hue, _saturation, _value) = RgbToHsv(WpfColor.FromRgb(r, g, b));
            UpdateAllUi(skipRgb: true);
        }
    }

    private void UpdateAllUi(bool skipHex = false, bool skipRgb = false)
    {
        _isUpdatingUi = true;
        try
        {
            SelectedColor = HsvToRgb(_hue, _saturation, _value);
            SvHueRect.Fill = new SolidColorBrush(HsvToRgb(_hue, 1.0, 1.0));
            NewColorPreview.Background = new SolidColorBrush(SelectedColor);

            if (SvCanvas.ActualWidth > 0 && SvCanvas.ActualHeight > 0)
            {
                Canvas.SetLeft(SvThumb, _saturation * SvCanvas.ActualWidth - SvThumb.Width / 2.0);
                Canvas.SetTop(SvThumb, (1.0 - _value) * SvCanvas.ActualHeight - SvThumb.Height / 2.0);
            }

            if (HueCanvas.ActualWidth > 0)
            {
                var x = (_hue / 360.0) * (HueCanvas.ActualWidth - HueThumb.Width);
                Canvas.SetLeft(HueThumb, Math.Clamp(x, 0, Math.Max(0, HueCanvas.ActualWidth - HueThumb.Width)));
            }

            if (!skipHex)
                HexBox.Text = $"#{SelectedColor.R:X2}{SelectedColor.G:X2}{SelectedColor.B:X2}";

            if (!skipRgb)
            {
                RBox.Text = SelectedColor.R.ToString(CultureInfo.InvariantCulture);
                GBox.Text = SelectedColor.G.ToString(CultureInfo.InvariantCulture);
                BBox.Text = SelectedColor.B.ToString(CultureInfo.InvariantCulture);
            }
        }
        finally
        {
            _isUpdatingUi = false;
        }
    }

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private static (double H, double S, double V) RgbToHsv(WpfColor c)
    {
        var r = c.R / 255.0;
        var g = c.G / 255.0;
        var b = c.B / 255.0;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        double h = 0;
        if (delta > 1e-6)
        {
            if (Math.Abs(max - r) < 1e-6)
                h = 60.0 * (((g - b) / delta) % 6.0);
            else if (Math.Abs(max - g) < 1e-6)
                h = 60.0 * ((b - r) / delta + 2.0);
            else
                h = 60.0 * ((r - g) / delta + 4.0);
        }
        if (h < 0) h += 360.0;

        var s = max <= 1e-6 ? 0.0 : delta / max;
        return (h, s, max);
    }

    private static WpfColor HsvToRgb(double h, double s, double v)
    {
        h = ((h % 360.0) + 360.0) % 360.0;
        var c = v * s;
        var x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        var m = v - c;

        var (r1, g1, b1) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x)
        };

        return WpfColor.FromRgb(
            (byte)Math.Clamp(Math.Round((r1 + m) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round((g1 + m) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round((b1 + m) * 255.0), 0, 255));
    }
}
