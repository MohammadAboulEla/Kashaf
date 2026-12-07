using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Kashaf.Models;
using Kashaf.Services;
using Forms = System.Windows.Forms;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfFonts = System.Windows.Media.Fonts;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfTextBox = System.Windows.Controls.TextBox;

namespace Kashaf.Views;

public partial class SettingsWindow : Window
{
    private sealed record LanguageChoice(string Code, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record ThemeChoice(WidgetTheme Theme, bool IsSavedCustom = false, bool IsUnsavedCustom = false)
    {
        public override string ToString() => IsUnsavedCustom ? "Custom" : Theme.Name;
    }

    private sealed record SelectionStyleChoice(SelectionStyle Style, bool IsSavedCustom = false, bool IsUnsavedCustom = false)
    {
        public override string ToString() => IsUnsavedCustom ? "Custom" : Style.Name;
    }

    private sealed record PositionChoice(PopupPositionOption Option, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record TextAlignChoice(PopupTextAlignmentOption Option, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record AppScopeChoice(TargetScopeMode Mode, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record FontChoice(string Name, bool IsGoogleFont)
    {
        public override string ToString() => IsGoogleFont ? $"{Name} (Google Font)" : Name;
    }

    private sealed record ProviderChoice(TranslationProviderOption Option, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record FallbackChoice(FallbackProviderOption Option, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private static readonly ProviderChoice[] ProviderChoices =
    [
        new(TranslationProviderOption.Bing, "Bing (Free)"),
        new(TranslationProviderOption.Microsoft, "Microsoft (Free)"),
        new(TranslationProviderOption.Google, "Google (Free)"),
        new(TranslationProviderOption.LocalLlm, "Local LLM (llama-server)")
    ];

    private static readonly FallbackChoice[] FallbackChoices =
    [
        new(FallbackProviderOption.None, "None"),
        new(FallbackProviderOption.Bing, "Bing (Free)"),
        new(FallbackProviderOption.Microsoft, "Microsoft (Free)"),
        new(FallbackProviderOption.Google, "Google (Free)"),
        new(FallbackProviderOption.LocalLlm, "Local LLM (llama-server)")
    ];

    private static readonly PositionChoice[] PositionChoices =
    [
        new(PopupPositionOption.CenterOverSelection, "Centered Over Selected Area"),
        new(PopupPositionOption.EndPoint, "Near End Point"),
        new(PopupPositionOption.TopRightAtEndPoint, "Top-Right Corner at End Point"),
        new(PopupPositionOption.TopRightAtStartPoint, "Top-Right Corner at Start Point"),
        new(PopupPositionOption.StartPoint, "Near Start Point"),
        new(PopupPositionOption.AboveSelection, "Above Selected Area"),
        new(PopupPositionOption.BelowSelection, "Below Selected Area")
    ];

    private static readonly TextAlignChoice[] TextAlignChoices =
    [
        new(PopupTextAlignmentOption.Auto, "Auto (Default)"),
        new(PopupTextAlignmentOption.Smart, "Smart (Auto-Detect)"),
        new(PopupTextAlignmentOption.Right, "Right"),
        new(PopupTextAlignmentOption.Center, "Center"),
        new(PopupTextAlignmentOption.Justify, "Justify")
    ];

    private static readonly AppScopeChoice[] AppScopeChoices =
    [
        new(TargetScopeMode.AllApps, "All Applications"),
        new(TargetScopeMode.OnlyListed, "Only Listed Apps"),
        new(TargetScopeMode.AllExcept, "All Except Listed Apps")
    ];

    private static readonly string[] FontWeightsList =
    [
        "Light",
        "Normal",
        "Medium",
        "SemiBold",
        "Bold",
        "ExtraBold"
    ];

    private static readonly LanguageChoice[] TargetLanguages =
    [
        new("ar", "Arabic (ar)"),
        new("en", "English (en)"),
        new("fr", "French (fr)"),
        new("de", "German (de)"),
        new("es", "Spanish (es)"),
        new("tr", "Turkish (tr)"),
        new("it", "Italian (it)"),
        new("ru", "Russian (ru)"),
        new("zh-CN", "Chinese Simplified (zh-CN)"),
        new("ja", "Japanese (ja)")
    ];

    private static readonly HashSet<string> RtlLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "ar", "he", "fa", "ur"
    };

    private bool _allowClose;
    private bool _isLoading = true;
    private bool _isRecording;
    private bool _isCustomTheme;
    private bool _isCustomSelectionStyle;
    private List<WidgetTheme> _savedWidgetThemes = [];
    private List<SelectionStyle> _savedSelectionStyles = [];
    private string _lastWidgetPresetId = "midnight";
    private string _lastSelectionPresetId = "ocean-blue";
    private readonly HashSet<string> _collapsedSections = new(StringComparer.OrdinalIgnoreCase);
    private Rect? _lastNormalBounds;
    private List<int> _selectedTriggerKeys = [TriggerKeyHelper.VK_SHIFT];
    private readonly HashSet<int> _recordingHeldKeys = [];
    private List<int> _recordingPeakKeys = [];
    private CancellationTokenSource? _fontDownloadCts;
    private DispatcherTimer? _pickAppTimer;
    private int _pickCountdownSeconds;

    private readonly Action<AppSettings> _onSave;
    private readonly Action<bool> _onRecordingChanged;
    private readonly Action _onRestartAsAdmin;
    private readonly Action _onQuit;
    private readonly Action<SettingsWindow>? _onHidden;
    private readonly Func<UpdateInfo?>? _getAvailableUpdate;
    private readonly LlamaServerService? _llamaServerService;

    public SettingsWindow(
        AppSettings currentSettings,
        IReadOnlyList<(string Tag, string DisplayName)> ocrLanguages,
        Action<AppSettings> onSave,
        Action<bool> onRecordingChanged,
        Action onRestartAsAdmin,
        Action onQuit,
        Action<SettingsWindow>? onHidden = null,
        Func<UpdateInfo?>? getAvailableUpdate = null,
        LlamaServerService? llamaServerService = null)
    {
        InitializeComponent();

        _onSave = onSave;
        _onRecordingChanged = onRecordingChanged;
        _onRestartAsAdmin = onRestartAsAdmin;
        _onQuit = onQuit;
        _onHidden = onHidden;
        _getAvailableUpdate = getAvailableUpdate;
        _llamaServerService = llamaServerService;
        if (_llamaServerService is not null)
        {
            _llamaServerService.StateChanged += OnLlamaServerStateChanged;
            UpdateLlamaServerStatus(_llamaServerService.State, _llamaServerService.StatusMessage);
        }

        if (ElevationService.IsAdministrator())
        {
            AdminButton.Content = "Admin Active";
            AdminButton.IsEnabled = false;
        }

        TargetLanguageCombo.ItemsSource = TargetLanguages;
        TranslationProviderCombo.ItemsSource = ProviderChoices;
        FallbackProviderCombo.ItemsSource = FallbackChoices;
        PopupPositionCombo.ItemsSource = PositionChoices;
        TextAlignCombo.ItemsSource = TextAlignChoices;
        FontWeightCombo.ItemsSource = FontWeightsList;
        AppScopeModeCombo.ItemsSource = AppScopeChoices;

        var ocrChoices = ocrLanguages
            .Select(l => new LanguageChoice(l.Tag, FormatOcrLanguageDisplay(l.Tag, l.DisplayName)))
            .ToList();
        if (ocrChoices.Count == 0)
            ocrChoices.Add(new LanguageChoice("en-US", "English (en-US)"));
        OcrLanguageCombo.ItemsSource = ocrChoices;

        var googleFontSet = new HashSet<string>(GoogleFontService.CuratedFonts, StringComparer.OrdinalIgnoreCase);
        var fontChoices = GoogleFontService.CuratedFonts
            .Select(name => new FontChoice(name, IsGoogleFont: true))
            .Concat(
                WpfFonts.SystemFontFamilies
                    .Select(f => f.Source)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Where(name => !googleFontSet.Contains(name))
                    .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                    .Select(name => new FontChoice(name, IsGoogleFont: false)))
            .ToList();
        FontFamilyCombo.ItemsSource = fontChoices;

        ApplySavedBounds(currentSettings);
        LoadFromSettings(currentSettings);
        _ = ApplyBrandFontAsync();
    }

    private async Task ApplyBrandFontAsync()
    {
        try
        {
            BrandArabicRun.FontFamily = GoogleFontService.ResolveFontFamily("Cairo");
            if (!GoogleFontService.HasCachedFont("Cairo") && await GoogleFontService.EnsureDownloadedAsync("Cairo"))
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    BrandArabicRun.FontFamily = GoogleFontService.ResolveFontFamily("Cairo");
                });
            }
        }
        catch (Exception ex)
        {
            AppLogger.LogError("SettingsWindow.ApplyBrandFontAsync", ex);
        }
    }

    public void ApplySavedBounds(AppSettings settings)
    {
        if (settings.SettingsWindowWidth is { } w && w >= MinWidth)
            Width = w;
        if (settings.SettingsWindowHeight is { } h && h >= MinHeight)
            Height = h;

        if (settings.SettingsWindowLeft is { } left && settings.SettingsWindowTop is { } top)
        {
            var vLeft = SystemParameters.VirtualScreenLeft;
            var vTop = SystemParameters.VirtualScreenTop;
            var vRight = vLeft + SystemParameters.VirtualScreenWidth;
            var vBottom = vTop + SystemParameters.VirtualScreenHeight;

            if (left + 80 > vLeft && left < vRight - 80 && top >= vTop && top < vBottom - 40)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left;
                Top = top;
                _lastNormalBounds = new Rect(left, top, Width, Height);
            }
        }
    }

    public void CaptureBoundsInto(AppSettings settings)
    {
        var rect = _lastNormalBounds ?? (WindowState == WindowState.Normal
            ? new Rect(Left, Top, ActualWidth > 0 ? ActualWidth : Width, ActualHeight > 0 ? ActualHeight : Height)
            : RestoreBounds);

        if (rect.Width >= MinWidth && rect.Height >= MinHeight &&
            !double.IsNaN(rect.Left) && !double.IsNaN(rect.Top))
        {
            settings.SettingsWindowLeft = rect.Left;
            settings.SettingsWindowTop = rect.Top;
            settings.SettingsWindowWidth = rect.Width;
            settings.SettingsWindowHeight = rect.Height;
        }

        settings.CollapsedSections = _collapsedSections
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void OnWindowBoundsChanged(object? sender, EventArgs e)
    {
        if (IsLoaded && IsVisible && WindowState == WindowState.Normal &&
            ActualWidth >= MinWidth && ActualHeight >= MinHeight &&
            !double.IsNaN(Left) && !double.IsNaN(Top))
        {
            _lastNormalBounds = new Rect(Left, Top, ActualWidth, ActualHeight);
        }
    }

    public void LoadFromSettings(AppSettings settings)
    {
        CancelRecording();
        _isLoading = true;
        try
        {
            EnabledCheckBox.IsChecked = settings.IsEnabled;

            _selectedTriggerKeys = settings.TriggerVirtualKeys is { Count: > 0 }
                ? settings.TriggerVirtualKeys.Select(TriggerKeyHelper.NormalizeVk).Distinct().ToList()
                : TriggerKeyHelper.FromLegacyOption(settings.TriggerKey);
            ShortcutDisplayBox.Text = TriggerKeyHelper.Format(_selectedTriggerKeys);

            var ocrItems = (IReadOnlyList<LanguageChoice>)OcrLanguageCombo.ItemsSource;
            OcrLanguageCombo.SelectedItem = ocrItems.FirstOrDefault(
                x => string.Equals(x.Code, settings.OcrLanguage, StringComparison.OrdinalIgnoreCase))
                ?? ocrItems[0];

            TargetLanguageCombo.SelectedItem = TargetLanguages.FirstOrDefault(
                x => string.Equals(x.Code, settings.TargetLanguage, StringComparison.OrdinalIgnoreCase))
                ?? TargetLanguages[0];

            TranslationProviderCombo.SelectedItem = ProviderChoices.FirstOrDefault(x => x.Option == settings.TranslationProvider)
                ?? ProviderChoices[0];
            FallbackProviderCombo.SelectedItem = FallbackChoices.FirstOrDefault(x => x.Option == settings.FallbackProvider)
                ?? FallbackChoices[0];
            LocalLlmUrlBox.Text = settings.LocalLlmBaseUrl;
            LocalLlmModelBox.Text = settings.LocalLlmModel;
            LocalLlmTempBox.Text = settings.LocalLlmTemperature.ToString("0.##", CultureInfo.InvariantCulture);
            LocalLlmPromptBox.Text = settings.LocalLlmSystemPrompt;
            LlamaExePathBox.Text = settings.LlamaServerExePath;
            LlamaModelPathBox.Text = settings.LlamaModelPath;
            LlamaPortBox.Text = settings.LlamaPort.ToString(CultureInfo.InvariantCulture);
            LlamaGpuLayersBox.Text = settings.LlamaGpuLayers.ToString(CultureInfo.InvariantCulture);
            LlamaCtxSizeBox.Text = settings.LlamaCtxSize.ToString(CultureInfo.InvariantCulture);
            LlamaExtraArgsBox.Text = settings.LlamaExtraArgs;
            LlamaAutoStartCheckBox.IsChecked = settings.LlamaAutoStart;
            UpdateLocalLlmPanelVisibility();

            MinDragSlider.Value = Math.Clamp(settings.MinDragDistance, 8, 60);
            PopupDurationSlider.Value = Math.Clamp(settings.PopupDurationSeconds, 0, 30);

            AutoHideMouseMoveCheckBox.IsChecked = settings.AutoHideOnMouseMove;
            AutoHideMouseDistanceSlider.Value = Math.Clamp(settings.AutoHideMouseDistance, 60, 600);
            AutoHideDistancePanel.IsEnabled = settings.AutoHideOnMouseMove;

            _savedWidgetThemes = settings.SavedWidgetThemes?.ToList() ?? [];
            _isCustomTheme = settings.CustomTheme is not null;
            _lastWidgetPresetId = string.IsNullOrWhiteSpace(settings.WidgetStyleId) ? "midnight" : settings.WidgetStyleId;
            RebuildWidgetPresetCombo(_lastWidgetPresetId, includeUnsavedCustom: _isCustomTheme);

            var activeTheme = settings.CustomTheme
                ?? (WidgetStyleCombo.SelectedItem as ThemeChoice)?.Theme
                ?? WidgetThemeRegistry.BuiltInThemes[0];
            MaxWidthSlider.Value = Math.Clamp(settings.PopupMaxWidth, 260, 720);
            PopulateDesignControlsFromTheme(activeTheme);

            _savedSelectionStyles = settings.SavedSelectionStyles?.ToList() ?? [];
            _isCustomSelectionStyle = settings.CustomSelectionStyle is not null;
            _lastSelectionPresetId = string.IsNullOrWhiteSpace(settings.SelectionStyleId) ? "ocean-blue" : settings.SelectionStyleId;
            RebuildSelectionPresetCombo(_lastSelectionPresetId, includeUnsavedCustom: _isCustomSelectionStyle);

            var activeSelectionStyle = settings.CustomSelectionStyle
                ?? (SelectionStyleCombo.SelectedItem as SelectionStyleChoice)?.Style
                ?? SelectionStyleRegistry.BuiltInStyles[0];
            PopulateSelectionControls(activeSelectionStyle);

            PopupPositionCombo.SelectedItem = PositionChoices.FirstOrDefault(x => x.Option == settings.PopupPosition)
                ?? PositionChoices[0];

            var fontItems = (IReadOnlyList<FontChoice>)FontFamilyCombo.ItemsSource;
            FontFamilyCombo.SelectedItem = fontItems.FirstOrDefault(
                f => string.Equals(f.Name, settings.PopupFontFamily, StringComparison.OrdinalIgnoreCase))
                ?? fontItems.FirstOrDefault(f => string.Equals(f.Name, "Segoe UI", StringComparison.OrdinalIgnoreCase))
                ?? fontItems.FirstOrDefault();

            FontWeightCombo.SelectedItem = FontWeightsList.FirstOrDefault(
                w => string.Equals(w, settings.PopupFontWeight, StringComparison.OrdinalIgnoreCase))
                ?? "Medium";

            FontSizeSlider.Value = Math.Clamp(settings.PopupFontSize, 12, 28);
            LineHeightSlider.Value = Math.Clamp(settings.PopupLineHeight, 1.0, 2.2);
            TextAlignCombo.SelectedItem = TextAlignChoices.FirstOrDefault(x => x.Option == settings.PopupTextAlignment)
                ?? TextAlignChoices[0];
            CoverSelectedAreaCheckBox.IsChecked = settings.CoverSelectedArea;
            UseSmartColorsCheckBox.IsChecked = settings.UseSmartColors;
            PreserveHighlightColorsCheckBox.IsChecked = settings.PreserveHighlightColors;

            ShowOriginalCheckBox.IsChecked = settings.ShowOriginalText;
            ShowShadowCheckBox.IsChecked = settings.ShowWidgetShadow;
            ShadowOptionsPanel.IsEnabled = settings.ShowWidgetShadow;
            AutoCopyCheckBox.IsChecked = settings.AutoCopyTranslation;
            StartWithWindowsCheckBox.IsChecked = settings.StartWithWindows;
            StartMinimizedCheckBox.IsChecked = settings.StartMinimizedToTray;
            NotifyOnUpdateCheckBox.IsChecked = settings.NotifyOnUpdate;
            RequireVisibleCursorCheckBox.IsChecked = settings.RequireVisibleCursor;
            ShowInScreenCaptureCheckBox.IsChecked = settings.ShowInScreenCapture;

            AppScopeModeCombo.SelectedItem = AppScopeChoices.FirstOrDefault(x => x.Mode == settings.AppScopeMode)
                ?? AppScopeChoices[0];
            ScopedAppsListBox.Items.Clear();
            foreach (var app in settings.ScopedApps)
                ScopedAppsListBox.Items.Add(app);
            UpdateScopedAppsPanelState();

            FontStatusText.Visibility = Visibility.Collapsed;
            UpdateSliderLabels();

            _collapsedSections.Clear();
            if (settings.CollapsedSections is not null)
            {
                foreach (var key in settings.CollapsedSections)
                {
                    if (!string.IsNullOrWhiteSpace(key))
                        _collapsedSections.Add(key);
                }
            }
            foreach (var expander in GetSectionExpanders())
            {
                if (expander.Tag is string key)
                    expander.IsExpanded = !_collapsedSections.Contains(key);
            }
        }
        finally
        {
            _isLoading = false;
        }

        UpdatePreview();
        UpdateSelectionPreview();
        SetAvailableUpdate(_getAvailableUpdate?.Invoke());
    }

    public void SetAvailableUpdate(UpdateInfo? info)
    {
        if (UpdateAvailableButton is null)
            return;

        if (info?.IsUpdateAvailable == true)
        {
            UpdateAvailableButton.Content = $"Update available ({info.TagName})";
            UpdateAvailableButton.Visibility = Visibility.Visible;
        }
        else
        {
            UpdateAvailableButton.Visibility = Visibility.Collapsed;
        }
    }

    public void ForceClose()
    {
        if (_llamaServerService is not null)
            _llamaServerService.StateChanged -= OnLlamaServerStateChanged;
        _fontDownloadCts?.Cancel();
        StopPickAppTimer();
        CancelRecording();
        _allowClose = true;
        Close();
    }

    private void PopulateDesignControlsFromTheme(WidgetTheme theme)
    {
        CornerRadiusSlider.Value = Math.Clamp(theme.CornerRadius, 0, 64);
        BorderWidthSlider.Value = Math.Clamp(theme.BorderThickness, 0, 6);

        var (padH, padV) = ParsePadding(theme.Padding);
        PaddingHSlider.Value = Math.Clamp(padH, 4, 32);
        PaddingVSlider.Value = Math.Clamp(padV, 2, 24);

        var bgColor = ParseWpfColor(theme.Background, WpfColor.FromArgb(0xF2, 0x20, 0x22, 0x25));
        BgOpacitySlider.Value = Math.Clamp(Math.Round(bgColor.A / 255.0 * 100.0), 20, 100);
        BgColorBox.Text = $"#{bgColor.R:X2}{bgColor.G:X2}{bgColor.B:X2}";
        UpdateSwatch(BgColorSwatch, BgColorBox.Text);

        BorderColorBox.Text = theme.BorderBrush;
        UpdateSwatch(BorderColorSwatch, theme.BorderBrush);

        TranslationColorBox.Text = theme.TranslationForeground;
        UpdateSwatch(TranslationColorSwatch, theme.TranslationForeground);

        SourceColorBox.Text = theme.SourceForeground;
        UpdateSwatch(SourceColorSwatch, theme.SourceForeground);

        ButtonFgColorBox.Text = theme.ButtonForeground;
        UpdateSwatch(ButtonFgColorSwatch, theme.ButtonForeground);

        ButtonBgColorBox.Text = theme.ButtonBackground;
        UpdateSwatch(ButtonBgColorSwatch, theme.ButtonBackground);

        ShowAccentBarCheckBox.IsChecked = !string.IsNullOrWhiteSpace(theme.AccentBarBrush);
        var accent = string.IsNullOrWhiteSpace(theme.AccentBarBrush) ? "#FF00D4FF" : theme.AccentBarBrush;
        AccentColorBox.Text = accent;
        AccentColorBox.IsEnabled = ShowAccentBarCheckBox.IsChecked == true;
        AccentColorSwatch.IsEnabled = ShowAccentBarCheckBox.IsChecked == true;
        UpdateSwatch(AccentColorSwatch, accent);

        ShadowBlurSlider.Value = Math.Clamp(theme.ShadowBlur, 0, 32);
        ShadowOpacitySlider.Value = Math.Clamp(Math.Round(theme.ShadowOpacity * 100.0), 0, 100);
        ShowActionButtonsCheckBox.IsChecked = theme.ShowActionButtons;
    }

    private WidgetTheme BuildThemeFromDesignUi()
    {
        var baseTheme = (WidgetStyleCombo.SelectedItem as ThemeChoice)?.Theme ?? WidgetThemeRegistry.BuiltInThemes[0];

        var bgRgb = ParseWpfColor(BgColorBox.Text, WpfColor.FromRgb(0x20, 0x22, 0x25));
        var bgAlpha = (byte)Math.Clamp(Math.Round(BgOpacitySlider.Value / 100.0 * 255.0), 51, 255);
        var bgHex = $"#{bgAlpha:X2}{bgRgb.R:X2}{bgRgb.G:X2}{bgRgb.B:X2}";

        var padH = (int)PaddingHSlider.Value;
        var padV = (int)PaddingVSlider.Value;

        return new WidgetTheme
        {
            Id = "custom",
            Name = $"{baseTheme.Name} (Custom)",
            Background = bgHex,
            BorderBrush = NormalizeHex(BorderColorBox.Text, baseTheme.BorderBrush),
            BorderThickness = BorderWidthSlider.Value,
            CornerRadius = CornerRadiusSlider.Value,
            SourceForeground = NormalizeHex(SourceColorBox.Text, baseTheme.SourceForeground),
            TranslationForeground = NormalizeHex(TranslationColorBox.Text, baseTheme.TranslationForeground),
            ButtonForeground = NormalizeHex(ButtonFgColorBox.Text, baseTheme.ButtonForeground),
            ButtonBackground = NormalizeHex(ButtonBgColorBox.Text, baseTheme.ButtonBackground),
            AccentBarBrush = ShowAccentBarCheckBox.IsChecked == true
                ? NormalizeHex(AccentColorBox.Text, "#FF00D4FF")
                : null,
            Padding = $"{padH},{padV}",
            ShadowOpacity = ShadowOpacitySlider.Value / 100.0,
            ShadowBlur = ShadowBlurSlider.Value,
            ShowActionButtons = ShowActionButtonsCheckBox.IsChecked != false
        };
    }

    private void OnRecordShortcutClick(object sender, RoutedEventArgs e)
    {
        if (_isRecording)
        {
            CancelRecording();
            return;
        }

        _isRecording = true;
        _recordingHeldKeys.Clear();
        _recordingPeakKeys.Clear();
        RecordShortcutButton.Content = "Cancel";
        ShortcutDisplayBox.Text = "Hold key(s)...";
        _onRecordingChanged(true);
    }

    private void OnResetShortcutClick(object sender, RoutedEventArgs e)
    {
        CancelRecording();
        _selectedTriggerKeys = [TriggerKeyHelper.VK_SHIFT];
        ShortcutDisplayBox.Text = TriggerKeyHelper.Format(_selectedTriggerKeys);
    }

    private void OnWindowPreviewKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (!_isRecording)
            return;

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            CancelRecording();
            return;
        }

        var vk = TriggerKeyHelper.NormalizeVk(KeyInterop.VirtualKeyFromKey(key));
        if (vk <= 0)
            return;

        _recordingHeldKeys.Add(vk);
        if (_recordingHeldKeys.Count >= _recordingPeakKeys.Count)
        {
            _recordingPeakKeys = _recordingHeldKeys.ToList();
            ShortcutDisplayBox.Text = TriggerKeyHelper.Format(_recordingPeakKeys);
        }
    }

    private void OnWindowPreviewKeyUp(object sender, WpfKeyEventArgs e)
    {
        if (!_isRecording)
            return;

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var vk = TriggerKeyHelper.NormalizeVk(KeyInterop.VirtualKeyFromKey(key));
        if (vk > 0)
            _recordingHeldKeys.Remove(vk);

        if (_recordingHeldKeys.Count == 0 && _recordingPeakKeys.Count > 0)
        {
            _selectedTriggerKeys = _recordingPeakKeys;
            StopRecordingState();
            ShortcutDisplayBox.Text = TriggerKeyHelper.Format(_selectedTriggerKeys);
        }
    }

    private void CancelRecording()
    {
        if (!_isRecording)
            return;

        StopRecordingState();
        ShortcutDisplayBox.Text = TriggerKeyHelper.Format(_selectedTriggerKeys);
    }

    private void StopRecordingState()
    {
        _isRecording = false;
        _recordingHeldKeys.Clear();
        _recordingPeakKeys.Clear();
        RecordShortcutButton.Content = "Record";
        _onRecordingChanged(false);
    }

    private void OnMinDragChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateSliderLabels();

    private void OnPopupDurationChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateSliderLabels();

    private void OnAutoHideMouseMoveChanged(object sender, RoutedEventArgs e)
    {
        if (AutoHideDistancePanel is not null)
            AutoHideDistancePanel.IsEnabled = AutoHideMouseMoveCheckBox.IsChecked == true;
    }

    private void OnAutoHideDistanceChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateSliderLabels();

    private void OnFontSizeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderLabels();
        if (!_isLoading)
            UpdatePreview();
        UpdateSelectionPreview();
    }

    private void OnLineHeightChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderLabels();
        if (!_isLoading)
            UpdatePreview();
    }

    private void OnPresetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading)
            return;

        if (WidgetStyleCombo.SelectedItem is ThemeChoice choice)
        {
            if (choice.IsUnsavedCustom)
            {
                UpdateWidgetPresetButtonState();
                return;
            }

            _isLoading = true;
            try
            {
                _isCustomTheme = false;
                _lastWidgetPresetId = choice.Theme.Id;
                RebuildWidgetPresetCombo(choice.Theme.Id, includeUnsavedCustom: false);
                PopulateDesignControlsFromTheme(choice.Theme);
                UpdateSliderLabels();
            }
            finally
            {
                _isLoading = false;
            }
            UpdatePreview();
        }
    }

    private void OnSaveWidgetPresetClick(object sender, RoutedEventArgs e)
    {
        var currentSaved = _savedWidgetThemes.FirstOrDefault(
            t => string.Equals(t.Id, _lastWidgetPresetId, StringComparison.OrdinalIgnoreCase));
        var defaultName = currentSaved?.Name ?? $"Custom {_savedWidgetThemes.Count + 1}";
        var name = PromptPresetName("Save Widget Preset", defaultName);
        if (string.IsNullOrWhiteSpace(name))
            return;

        var existingIdx = _savedWidgetThemes.FindIndex(
            t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        var custom = BuildThemeFromDesignUi() with
        {
            Id = existingIdx >= 0 ? _savedWidgetThemes[existingIdx].Id : $"user-{Guid.NewGuid():N}"[..16],
            Name = name
        };

        if (existingIdx >= 0)
            _savedWidgetThemes[existingIdx] = custom;
        else
            _savedWidgetThemes.Add(custom);

        _isCustomTheme = false;
        _lastWidgetPresetId = custom.Id;

        _isLoading = true;
        try
        {
            RebuildWidgetPresetCombo(custom.Id, includeUnsavedCustom: false);
        }
        finally
        {
            _isLoading = false;
        }
        UpdatePreview();
    }

    private void OnResetOrDeleteWidgetPresetClick(object sender, RoutedEventArgs e)
    {
        if (WidgetStyleCombo.SelectedItem is ThemeChoice choice && choice.IsSavedCustom)
        {
            _savedWidgetThemes.RemoveAll(t => string.Equals(t.Id, choice.Theme.Id, StringComparison.OrdinalIgnoreCase));
            _isCustomTheme = false;
            _lastWidgetPresetId = WidgetThemeRegistry.BuiltInThemes[0].Id;

            _isLoading = true;
            try
            {
                RebuildWidgetPresetCombo(_lastWidgetPresetId, includeUnsavedCustom: false);
                var fallback = (WidgetStyleCombo.SelectedItem as ThemeChoice)?.Theme ?? WidgetThemeRegistry.BuiltInThemes[0];
                PopulateDesignControlsFromTheme(fallback);
                UpdateSliderLabels();
            }
            finally
            {
                _isLoading = false;
            }
            UpdatePreview();
            return;
        }

        _isLoading = true;
        try
        {
            _isCustomTheme = false;
            RebuildWidgetPresetCombo(_lastWidgetPresetId, includeUnsavedCustom: false);
            var target = (WidgetStyleCombo.SelectedItem as ThemeChoice)?.Theme ?? WidgetThemeRegistry.BuiltInThemes[0];
            PopulateDesignControlsFromTheme(target);
            MaxWidthSlider.Value = 420;
            UpdateSliderLabels();
        }
        finally
        {
            _isLoading = false;
        }
        UpdatePreview();
    }

    private void OnDesignChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderLabels();
        if (_isLoading)
            return;

        EnsureUnsavedCustomWidgetSelected();
        UpdatePreview();
    }

    private void OnDesignCheckChanged(object sender, RoutedEventArgs e)
    {
        if (AccentColorBox is not null && AccentColorSwatch is not null)
        {
            var enabled = ShowAccentBarCheckBox.IsChecked == true;
            AccentColorBox.IsEnabled = enabled;
            AccentColorSwatch.IsEnabled = enabled;
        }

        if (_isLoading)
            return;

        EnsureUnsavedCustomWidgetSelected();
        UpdatePreview();
    }

    private void OnColorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not WpfTextBox tb)
            return;

        UpdateSwatchForBox(tb);

        if (_isLoading)
            return;

        EnsureUnsavedCustomWidgetSelected();
        UpdatePreview();
    }

    private void OnPickColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is not WpfButton btn || btn.Tag is not string tag)
            return;

        var targetBox = tag switch
        {
            "Bg" => BgColorBox,
            "Border" => BorderColorBox,
            "Translation" => TranslationColorBox,
            "Source" => SourceColorBox,
            "ButtonFg" => ButtonFgColorBox,
            "ButtonBg" => ButtonBgColorBox,
            "Accent" => AccentColorBox,
            "SelFill" => SelectionFillColorBox,
            "SelBorder" => SelectionBorderColorBox,
            _ => null
        };
        if (targetBox is null)
            return;

        var current = ParseWpfColor(targetBox.Text, WpfColor.FromRgb(0x20, 0x22, 0x25));
        using var dlg = new Forms.ColorDialog
        {
            FullOpen = true,
            Color = System.Drawing.Color.FromArgb(current.A, current.R, current.G, current.B)
        };

        if (dlg.ShowDialog() != Forms.DialogResult.OK)
            return;

        if (tag is "Bg" or "SelFill" or "SelBorder")
        {
            targetBox.Text = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
        }
        else
        {
            // Preserve existing alpha if the user had an #AARRGGBB value.
            var alpha = current.A == 0 ? (byte)255 : current.A;
            targetBox.Text = $"#{alpha:X2}{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
        }
    }

    private void OnAppearanceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoading)
            UpdatePreview();
        UpdateSelectionPreview();
    }

    private void OnCheckPreviewChanged(object sender, RoutedEventArgs e)
    {
        if (!_isLoading)
            UpdatePreview();
        UpdateSelectionPreview();
    }

    private void OnShadowCheckChanged(object sender, RoutedEventArgs e)
    {
        if (ShadowOptionsPanel is not null)
            ShadowOptionsPanel.IsEnabled = ShowShadowCheckBox.IsChecked != false;

        if (!_isLoading)
            UpdatePreview();
        UpdateSelectionPreview();
    }

    private async void OnFontFamilyChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading)
            return;

        UpdatePreview();

        if (FontFamilyCombo.SelectedItem is not FontChoice choice || !choice.IsGoogleFont)
        {
            FontStatusText.Visibility = Visibility.Collapsed;
            return;
        }

        if (GoogleFontService.HasCachedFont(choice.Name))
        {
            FontStatusText.Visibility = Visibility.Collapsed;
            return;
        }

        _fontDownloadCts?.Cancel();
        _fontDownloadCts?.Dispose();
        _fontDownloadCts = new CancellationTokenSource();
        var ct = _fontDownloadCts.Token;

        FontStatusText.Text = $"Downloading {choice.Name} from Google Fonts...";
        FontStatusText.Visibility = Visibility.Visible;

        try
        {
            var ok = await GoogleFontService.EnsureDownloadedAsync(choice.Name, ct);
            if (!ct.IsCancellationRequested)
            {
                FontStatusText.Text = ok ? $"{choice.Name} ready." : $"Failed to download {choice.Name}.";
                UpdatePreview();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            if (!ct.IsCancellationRequested)
                FontStatusText.Text = $"Failed to download {choice.Name}.";
        }
    }

    private void UpdateSliderLabels()
    {
        if (!IsInitialized)
            return;

        if (MinDragValueText is not null)
            MinDragValueText.Text = $"{(int)MinDragSlider.Value} px";

        if (PopupDurationValueText is not null)
        {
            var sec = (int)PopupDurationSlider.Value;
            PopupDurationValueText.Text = sec == 0 ? "Manual" : $"{sec} s";
        }

        if (AutoHideMouseDistanceValueText is not null)
            AutoHideMouseDistanceValueText.Text = $"{(int)AutoHideMouseDistanceSlider.Value} px";

        if (FontSizeValueText is not null)
            FontSizeValueText.Text = $"{(int)FontSizeSlider.Value} pt";

        if (LineHeightValueText is not null)
            LineHeightValueText.Text = $"{LineHeightSlider.Value:0.00}x";

        if (CornerRadiusValueText is not null)
            CornerRadiusValueText.Text = $"{(int)CornerRadiusSlider.Value} px";

        if (BorderWidthValueText is not null)
            BorderWidthValueText.Text = $"{BorderWidthSlider.Value:0.#} px";

        if (MaxWidthValueText is not null)
            MaxWidthValueText.Text = $"{(int)MaxWidthSlider.Value} px";

        if (PaddingHValueText is not null)
            PaddingHValueText.Text = $"{(int)PaddingHSlider.Value} px";

        if (PaddingVValueText is not null)
            PaddingVValueText.Text = $"{(int)PaddingVSlider.Value} px";

        if (BgOpacityValueText is not null)
            BgOpacityValueText.Text = $"{(int)BgOpacitySlider.Value}%";

        if (ShadowBlurValueText is not null)
            ShadowBlurValueText.Text = $"{(int)ShadowBlurSlider.Value} px";

        if (ShadowOpacityValueText is not null)
            ShadowOpacityValueText.Text = $"{(int)ShadowOpacitySlider.Value}%";

        if (SelectionFillOpacityValueText is not null)
            SelectionFillOpacityValueText.Text = $"{(int)SelectionFillOpacitySlider.Value}%";

        if (SelectionBorderOpacityValueText is not null)
            SelectionBorderOpacityValueText.Text = $"{(int)SelectionBorderOpacitySlider.Value}%";

        if (SelectionBorderWidthValueText is not null)
            SelectionBorderWidthValueText.Text = $"{SelectionBorderWidthSlider.Value:0.#} px";

        if (SelectionCornerRadiusValueText is not null)
            SelectionCornerRadiusValueText.Text = $"{(int)SelectionCornerRadiusSlider.Value} px";
    }

    private void UpdatePreview()
    {
        if (!IsInitialized || PreviewCard is null)
            return;

        var theme = _isCustomTheme
            ? BuildThemeFromDesignUi()
            : ((WidgetStyleCombo.SelectedItem as ThemeChoice)?.Theme ?? WidgetThemeRegistry.BuiltInThemes[0]);

        var fontFamily = (FontFamilyCombo.SelectedItem as FontChoice)?.Name ?? "Segoe UI";
        var fontWeight = FontWeightCombo.SelectedItem as string ?? "Medium";
        var fontSize = (int)FontSizeSlider.Value;
        var lineHeight = LineHeightSlider.Value;
        var showOriginal = ShowOriginalCheckBox.IsChecked != false;
        var showShadow = ShowShadowCheckBox.IsChecked != false;
        var targetLang = (TargetLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "ar";
        var isRtl = RtlLanguages.Contains(targetLang);

        var textAlign = (TextAlignCombo.SelectedItem as TextAlignChoice)?.Option ?? PopupTextAlignmentOption.Auto;
        PreviewCard.MaxWidth = MaxWidthSlider.Value;
        PreviewCard.ApplyStyle(theme, fontFamily, fontSize, fontWeight, showOriginal, showShadow, lineHeight, textAlign);
        if (isRtl)
            PreviewCard.SetContent("Adventure", "مغامرة", isRtl: true, canRefresh: true);
        else
            PreviewCard.SetContent("Hello world", "Sample translation preview", isRtl: false, canRefresh: true);
    }

    private AppSettings BuildSettingsFromUi()
    {
        CancelRecording();
        var settings = new AppSettings
        {
            IsEnabled = EnabledCheckBox.IsChecked == true,
            TriggerVirtualKeys = _selectedTriggerKeys.Count > 0 ? [.. _selectedTriggerKeys] : [TriggerKeyHelper.VK_SHIFT],
            OcrLanguage = (OcrLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "en-US",
            TargetLanguage = (TargetLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "ar",
            TranslationProvider = (TranslationProviderCombo.SelectedItem as ProviderChoice)?.Option ?? TranslationProviderOption.Bing,
            FallbackProvider = (FallbackProviderCombo.SelectedItem as FallbackChoice)?.Option ?? FallbackProviderOption.Microsoft,
            LocalLlmBaseUrl = string.IsNullOrWhiteSpace(LocalLlmUrlBox.Text) ? "http://127.0.0.1:8080/v1" : LocalLlmUrlBox.Text.Trim(),
            LocalLlmModel = string.IsNullOrWhiteSpace(LocalLlmModelBox.Text) ? "local-model" : LocalLlmModelBox.Text.Trim(),
            LocalLlmTemperature = double.TryParse(LocalLlmTempBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedTemp)
                ? Math.Clamp(parsedTemp, 0.0, 2.0)
                : 0.1,
            LocalLlmSystemPrompt = string.IsNullOrWhiteSpace(LocalLlmPromptBox.Text)
                ? "You are a professional translator. Translate the user's text into natural, concise {target}. Output only the translation with no explanation."
                : LocalLlmPromptBox.Text.Trim(),
            LlamaServerExePath = LlamaExePathBox.Text?.Trim() ?? string.Empty,
            LlamaModelPath = LlamaModelPathBox.Text?.Trim() ?? string.Empty,
            LlamaPort = int.TryParse(LlamaPortBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedPort)
                ? Math.Clamp(parsedPort, 1, 65535)
                : 8080,
            LlamaGpuLayers = int.TryParse(LlamaGpuLayersBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedNgl)
                ? Math.Clamp(parsedNgl, 0, 999)
                : 99,
            LlamaCtxSize = int.TryParse(LlamaCtxSizeBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedCtx)
                ? Math.Clamp(parsedCtx, 256, 131072)
                : 4096,
            LlamaExtraArgs = LlamaExtraArgsBox.Text?.Trim() ?? string.Empty,
            LlamaAutoStart = LlamaAutoStartCheckBox.IsChecked == true,
            MinDragDistance = (int)MinDragSlider.Value,
            PopupDurationSeconds = (int)PopupDurationSlider.Value,
            AutoHideOnMouseMove = AutoHideMouseMoveCheckBox.IsChecked == true,
            AutoHideMouseDistance = (int)AutoHideMouseDistanceSlider.Value,
            AutoCopyTranslation = AutoCopyCheckBox.IsChecked == true,
            StartWithWindows = StartWithWindowsCheckBox.IsChecked == true,
            StartMinimizedToTray = StartMinimizedCheckBox.IsChecked == true,
            NotifyOnUpdate = NotifyOnUpdateCheckBox.IsChecked == true,
            WidgetStyleId = (WidgetStyleCombo.SelectedItem as ThemeChoice) is { IsUnsavedCustom: false } wt
                ? wt.Theme.Id
                : _lastWidgetPresetId,
            CustomTheme = _isCustomTheme ? BuildThemeFromDesignUi() : null,
            SavedWidgetThemes = [.. _savedWidgetThemes],
            SelectionStyleId = (SelectionStyleCombo.SelectedItem as SelectionStyleChoice) is { IsUnsavedCustom: false } ss
                ? ss.Style.Id
                : _lastSelectionPresetId,
            CustomSelectionStyle = _isCustomSelectionStyle ? BuildSelectionStyleFromUi() : null,
            SavedSelectionStyles = [.. _savedSelectionStyles],
            PopupMaxWidth = (int)MaxWidthSlider.Value,
            PopupPosition = (PopupPositionCombo.SelectedItem as PositionChoice)?.Option ?? PopupPositionOption.CenterOverSelection,
            CoverSelectedArea = CoverSelectedAreaCheckBox.IsChecked == true,
            UseSmartColors = UseSmartColorsCheckBox.IsChecked == true,
            PreserveHighlightColors = PreserveHighlightColorsCheckBox.IsChecked == true,
            PopupFontFamily = (FontFamilyCombo.SelectedItem as FontChoice)?.Name ?? "Segoe UI",
            PopupFontSize = (int)FontSizeSlider.Value,
            PopupLineHeight = Math.Round(LineHeightSlider.Value, 2),
            PopupTextAlignment = (TextAlignCombo.SelectedItem as TextAlignChoice)?.Option ?? PopupTextAlignmentOption.Auto,
            PopupFontWeight = FontWeightCombo.SelectedItem as string ?? "Medium",
            ShowOriginalText = ShowOriginalCheckBox.IsChecked != false,
            ShowWidgetShadow = ShowShadowCheckBox.IsChecked != false,
            RequireVisibleCursor = RequireVisibleCursorCheckBox.IsChecked != false,
            ShowInScreenCapture = ShowInScreenCaptureCheckBox.IsChecked == true,
            AppScopeMode = (AppScopeModeCombo.SelectedItem as AppScopeChoice)?.Mode ?? TargetScopeMode.AllApps,
            ScopedApps = ScopedAppsListBox.Items.Cast<string>().ToList(),
            CollapsedSections = _collapsedSections.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList()
        };
        CaptureBoundsInto(settings);
        return settings;
    }

    private void OnAppScopeModeChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateScopedAppsPanelState();
    }

    private void OnProviderSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateLocalLlmPanelVisibility();
    }

    private void UpdateLocalLlmPanelVisibility()
    {
        if (LocalLlmPanel is null)
            return;

        var primary = (TranslationProviderCombo.SelectedItem as ProviderChoice)?.Option;
        var fallback = (FallbackProviderCombo.SelectedItem as FallbackChoice)?.Option;
        LocalLlmPanel.Visibility = primary == TranslationProviderOption.LocalLlm || fallback == FallbackProviderOption.LocalLlm
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void UpdateScopedAppsPanelState()
    {
        if (ScopedAppsPanel is null)
            return;

        var mode = (AppScopeModeCombo.SelectedItem as AppScopeChoice)?.Mode ?? TargetScopeMode.AllApps;
        ScopedAppsPanel.IsEnabled = mode != TargetScopeMode.AllApps;
    }

    private void OnAddAppClick(object sender, RoutedEventArgs e)
    {
        AddScopedApp(AppNameTextBox.Text);
        AppNameTextBox.Clear();
    }

    private void OnRemoveAppClick(object sender, RoutedEventArgs e)
    {
        if (ScopedAppsListBox.SelectedItem is string selected)
            ScopedAppsListBox.Items.Remove(selected);
    }

    private void OnPickAppClick(object sender, RoutedEventArgs e)
    {
        if (_pickAppTimer is not null)
        {
            StopPickAppTimer();
            return;
        }

        _pickCountdownSeconds = 3;
        PickAppButton.Content = $"Switch ({_pickCountdownSeconds}s)";

        _pickAppTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _pickAppTimer.Tick += (_, _) =>
        {
            _pickCountdownSeconds--;
            if (_pickCountdownSeconds > 0)
            {
                PickAppButton.Content = $"Switch ({_pickCountdownSeconds}s)";
                return;
            }

            StopPickAppTimer();
            var exe = ForegroundAppService.GetForegroundExeName();
            var selfExe = $"{Process.GetCurrentProcess().ProcessName}.exe";
            if (!string.IsNullOrWhiteSpace(exe) && !string.Equals(exe, selfExe, StringComparison.OrdinalIgnoreCase))
                AddScopedApp(exe);
        };
        _pickAppTimer.Start();
    }

    private void StopPickAppTimer()
    {
        if (_pickAppTimer is not null)
        {
            _pickAppTimer.Stop();
            _pickAppTimer = null;
        }
        PickAppButton.Content = "Pick (3s)";
    }

    private void AddScopedApp(string? rawName)
    {
        var name = rawName?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return;

        foreach (string existing in ScopedAppsListBox.Items)
        {
            if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase))
                return;
        }

        ScopedAppsListBox.Items.Add(name);
    }

    private void UpdateSwatchForBox(WpfTextBox tb)
    {
        if (tb == BgColorBox) UpdateSwatch(BgColorSwatch, tb.Text);
        else if (tb == BorderColorBox) UpdateSwatch(BorderColorSwatch, tb.Text);
        else if (tb == TranslationColorBox) UpdateSwatch(TranslationColorSwatch, tb.Text);
        else if (tb == SourceColorBox) UpdateSwatch(SourceColorSwatch, tb.Text);
        else if (tb == ButtonFgColorBox) UpdateSwatch(ButtonFgColorSwatch, tb.Text);
        else if (tb == ButtonBgColorBox) UpdateSwatch(ButtonBgColorSwatch, tb.Text);
        else if (tb == AccentColorBox) UpdateSwatch(AccentColorSwatch, tb.Text);
        else if (tb == SelectionFillColorBox) UpdateSwatch(SelectionFillColorSwatch, tb.Text);
        else if (tb == SelectionBorderColorBox) UpdateSwatch(SelectionBorderColorSwatch, tb.Text);
    }

    private void PopulateSelectionControls(SelectionStyle style)
    {
        var fillRgb = SelectionStyle.ParseHexRgb(style.FillColor, WpfColor.FromRgb(0x00, 0x78, 0xD4));
        SelectionFillColorBox.Text = $"#{fillRgb.R:X2}{fillRgb.G:X2}{fillRgb.B:X2}";
        UpdateSwatch(SelectionFillColorSwatch, SelectionFillColorBox.Text);

        var borderRgb = SelectionStyle.ParseHexRgb(style.BorderColor, WpfColor.FromRgb(0x00, 0x78, 0xD4));
        SelectionBorderColorBox.Text = $"#{borderRgb.R:X2}{borderRgb.G:X2}{borderRgb.B:X2}";
        UpdateSwatch(SelectionBorderColorSwatch, SelectionBorderColorBox.Text);

        SelectionFillOpacitySlider.Value = Math.Clamp(style.FillOpacity, 0, 100);
        SelectionBorderOpacitySlider.Value = Math.Clamp(style.BorderOpacity, 0, 100);
        SelectionBorderWidthSlider.Value = Math.Clamp(style.BorderThickness, 0, 6);
        SelectionCornerRadiusSlider.Value = Math.Clamp(style.CornerRadius, 0, 64);
        SelectionDashedCheckBox.IsChecked = style.DashedBorder;
    }

    private SelectionStyle BuildSelectionStyleFromUi()
    {
        var baseStyle = (SelectionStyleCombo.SelectedItem as SelectionStyleChoice)?.Style ?? SelectionStyleRegistry.BuiltInStyles[0];
        var fillRgb = SelectionStyle.ParseHexRgb(SelectionFillColorBox.Text, WpfColor.FromRgb(0x00, 0x78, 0xD4));
        var borderRgb = SelectionStyle.ParseHexRgb(SelectionBorderColorBox.Text, WpfColor.FromRgb(0x00, 0x78, 0xD4));

        return new SelectionStyle
        {
            Id = "custom",
            Name = $"{baseStyle.Name} (Custom)",
            FillColor = $"#{fillRgb.R:X2}{fillRgb.G:X2}{fillRgb.B:X2}",
            FillOpacity = (int)SelectionFillOpacitySlider.Value,
            BorderColor = $"#{borderRgb.R:X2}{borderRgb.G:X2}{borderRgb.B:X2}",
            BorderOpacity = (int)SelectionBorderOpacitySlider.Value,
            BorderThickness = SelectionBorderWidthSlider.Value,
            CornerRadius = SelectionCornerRadiusSlider.Value,
            DashedBorder = SelectionDashedCheckBox.IsChecked == true
        };
    }

    private void UpdateSelectionPreview()
    {
        if (!IsInitialized || SelectionPreviewRect is null)
            return;

        var style = _isCustomSelectionStyle
            ? BuildSelectionStyleFromUi()
            : ((SelectionStyleCombo.SelectedItem as SelectionStyleChoice)?.Style ?? SelectionStyleRegistry.BuiltInStyles[0]);

        SelectionPreviewRect.Fill = style.CreateFillBrush();
        SelectionPreviewRect.Stroke = style.CreateBorderBrush();
        SelectionPreviewRect.StrokeThickness = Math.Clamp(style.BorderThickness, 0, 6);
        var radius = Math.Clamp(style.CornerRadius, 0, 64);
        SelectionPreviewRect.RadiusX = radius;
        SelectionPreviewRect.RadiusY = radius;
        SelectionPreviewRect.StrokeDashArray = style.DashedBorder ? new DoubleCollection { 4, 3 } : null;
    }

    private void OnSelectionPresetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading)
            return;

        if (SelectionStyleCombo.SelectedItem is SelectionStyleChoice choice)
        {
            if (choice.IsUnsavedCustom)
            {
                UpdateSelectionPresetButtonState();
                return;
            }

            _isLoading = true;
            try
            {
                _isCustomSelectionStyle = false;
                _lastSelectionPresetId = choice.Style.Id;
                RebuildSelectionPresetCombo(choice.Style.Id, includeUnsavedCustom: false);
                PopulateSelectionControls(choice.Style);
                UpdateSliderLabels();
            }
            finally
            {
                _isLoading = false;
            }
            UpdateSelectionPreview();
        }
    }

    private void OnSaveSelectionPresetClick(object sender, RoutedEventArgs e)
    {
        var currentSaved = _savedSelectionStyles.FirstOrDefault(
            s => string.Equals(s.Id, _lastSelectionPresetId, StringComparison.OrdinalIgnoreCase));
        var defaultName = currentSaved?.Name ?? $"Custom {_savedSelectionStyles.Count + 1}";
        var name = PromptPresetName("Save Selection Preset", defaultName);
        if (string.IsNullOrWhiteSpace(name))
            return;

        var existingIdx = _savedSelectionStyles.FindIndex(
            s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        var custom = BuildSelectionStyleFromUi() with
        {
            Id = existingIdx >= 0 ? _savedSelectionStyles[existingIdx].Id : $"user-{Guid.NewGuid():N}"[..16],
            Name = name
        };

        if (existingIdx >= 0)
            _savedSelectionStyles[existingIdx] = custom;
        else
            _savedSelectionStyles.Add(custom);

        _isCustomSelectionStyle = false;
        _lastSelectionPresetId = custom.Id;

        _isLoading = true;
        try
        {
            RebuildSelectionPresetCombo(custom.Id, includeUnsavedCustom: false);
        }
        finally
        {
            _isLoading = false;
        }
        UpdateSelectionPreview();
    }

    private void OnResetOrDeleteSelectionPresetClick(object sender, RoutedEventArgs e)
    {
        if (SelectionStyleCombo.SelectedItem is SelectionStyleChoice choice && choice.IsSavedCustom)
        {
            _savedSelectionStyles.RemoveAll(s => string.Equals(s.Id, choice.Style.Id, StringComparison.OrdinalIgnoreCase));
            _isCustomSelectionStyle = false;
            _lastSelectionPresetId = SelectionStyleRegistry.BuiltInStyles[0].Id;

            _isLoading = true;
            try
            {
                RebuildSelectionPresetCombo(_lastSelectionPresetId, includeUnsavedCustom: false);
                var fallback = (SelectionStyleCombo.SelectedItem as SelectionStyleChoice)?.Style ?? SelectionStyleRegistry.BuiltInStyles[0];
                PopulateSelectionControls(fallback);
                UpdateSliderLabels();
            }
            finally
            {
                _isLoading = false;
            }
            UpdateSelectionPreview();
            return;
        }

        _isLoading = true;
        try
        {
            _isCustomSelectionStyle = false;
            RebuildSelectionPresetCombo(_lastSelectionPresetId, includeUnsavedCustom: false);
            var target = (SelectionStyleCombo.SelectedItem as SelectionStyleChoice)?.Style ?? SelectionStyleRegistry.BuiltInStyles[0];
            PopulateSelectionControls(target);
            UpdateSliderLabels();
        }
        finally
        {
            _isLoading = false;
        }
        UpdateSelectionPreview();
    }

    private void OnSelectionDesignChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderLabels();
        if (_isLoading)
            return;

        EnsureUnsavedCustomSelectionSelected();
        UpdateSelectionPreview();
    }

    private void OnSelectionCheckChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading)
            return;

        EnsureUnsavedCustomSelectionSelected();
        UpdateSelectionPreview();
    }

    private void OnSelectionColorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not WpfTextBox tb)
            return;

        UpdateSwatchForBox(tb);

        if (_isLoading)
            return;

        EnsureUnsavedCustomSelectionSelected();
        UpdateSelectionPreview();
    }

    private void RebuildWidgetPresetCombo(string? selectId, bool includeUnsavedCustom)
    {
        var choices = WidgetThemeRegistry.GetAllThemes()
            .Select(t => new ThemeChoice(t))
            .Concat(_savedWidgetThemes.Select(t => new ThemeChoice(t, IsSavedCustom: true)))
            .ToList();

        ThemeChoice? target = null;
        if (includeUnsavedCustom)
        {
            var customChoice = new ThemeChoice(new WidgetTheme { Id = "custom", Name = "Custom" }, IsUnsavedCustom: true);
            choices.Add(customChoice);
            target = customChoice;
        }
        else
        {
            target = choices.FirstOrDefault(x => string.Equals(x.Theme.Id, selectId, StringComparison.OrdinalIgnoreCase))
                ?? choices[0];
        }

        WidgetStyleCombo.ItemsSource = choices;
        WidgetStyleCombo.SelectedItem = target;
        UpdateWidgetPresetButtonState();
    }

    private void RebuildSelectionPresetCombo(string? selectId, bool includeUnsavedCustom)
    {
        var choices = SelectionStyleRegistry.BuiltInStyles
            .Select(s => new SelectionStyleChoice(s))
            .Concat(_savedSelectionStyles.Select(s => new SelectionStyleChoice(s, IsSavedCustom: true)))
            .ToList();

        SelectionStyleChoice? target = null;
        if (includeUnsavedCustom)
        {
            var customChoice = new SelectionStyleChoice(new SelectionStyle { Id = "custom", Name = "Custom" }, IsUnsavedCustom: true);
            choices.Add(customChoice);
            target = customChoice;
        }
        else
        {
            target = choices.FirstOrDefault(x => string.Equals(x.Style.Id, selectId, StringComparison.OrdinalIgnoreCase))
                ?? choices[0];
        }

        SelectionStyleCombo.ItemsSource = choices;
        SelectionStyleCombo.SelectedItem = target;
        UpdateSelectionPresetButtonState();
    }

    private void EnsureUnsavedCustomWidgetSelected()
    {
        _isCustomTheme = true;
        if (WidgetStyleCombo.SelectedItem is ThemeChoice { IsUnsavedCustom: true })
            return;

        _isLoading = true;
        try
        {
            RebuildWidgetPresetCombo(null, includeUnsavedCustom: true);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void EnsureUnsavedCustomSelectionSelected()
    {
        _isCustomSelectionStyle = true;
        if (SelectionStyleCombo.SelectedItem is SelectionStyleChoice { IsUnsavedCustom: true })
            return;

        _isLoading = true;
        try
        {
            RebuildSelectionPresetCombo(null, includeUnsavedCustom: true);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void UpdateWidgetPresetButtonState()
    {
        if (ResetOrDeleteWidgetPresetButton is null)
            return;

        ResetOrDeleteWidgetPresetButton.Content = WidgetStyleCombo.SelectedItem is ThemeChoice { IsSavedCustom: true }
            ? "Delete"
            : "Reset";
    }

    private void UpdateSelectionPresetButtonState()
    {
        if (ResetOrDeleteSelectionPresetButton is null)
            return;

        ResetOrDeleteSelectionPresetButton.Content = SelectionStyleCombo.SelectedItem is SelectionStyleChoice { IsSavedCustom: true }
            ? "Delete"
            : "Reset";
    }

    private string? PromptPresetName(string title, string defaultName)
    {
        var dialog = new Window
        {
            Title = title,
            Style = (Style)System.Windows.Application.Current.FindResource("ModernWindowStyle"),
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            MinWidth = 300
        };

        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(new TextBlock
        {
            Text = "Preset name:",
            Margin = new Thickness(0, 0, 0, 6)
        });

        var inputBox = new WpfTextBox
        {
            Text = defaultName,
            MinWidth = 260,
            Padding = new Thickness(6, 4, 6, 4)
        };
        inputBox.SelectAll();
        root.Children.Add(inputBox);

        var buttons = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };

        var cancelBtn = new WpfButton
        {
            Content = "Cancel",
            IsCancel = true,
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(0, 0, 8, 0)
        };
        var okBtn = new WpfButton
        {
            Content = "Save",
            IsDefault = true,
            Padding = new Thickness(14, 5, 14, 5)
        };
        okBtn.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(inputBox.Text))
                dialog.DialogResult = true;
        };

        buttons.Children.Add(cancelBtn);
        buttons.Children.Add(okBtn);
        root.Children.Add(buttons);
        dialog.Content = root;
        dialog.Loaded += (_, _) => inputBox.Focus();

        return dialog.ShowDialog() == true ? inputBox.Text.Trim() : null;
    }

    private static string FormatOcrLanguageDisplay(string tag, string displayName)
    {
        var parenIdx = displayName.IndexOf('(');
        var baseName = parenIdx > 0 ? displayName[..parenIdx].Trim() : displayName.Trim();
        var displayTag = tag.StartsWith("ar", StringComparison.OrdinalIgnoreCase) ? "ar-EG" : tag;
        return $"{baseName} ({displayTag})";
    }

    private IEnumerable<Expander> GetSectionExpanders() =>
    [
        CaptureShortcutExpander,
        LanguagesTranslatorExpander,
        PopupDismissalExpander,
        AppScopeExpander,
        StartupBehaviorExpander,
        BackupRestoreExpander,
        PresetTypographyExpander,
        ShapeSpacingExpander,
        ColorsExpander,
        EffectsDisplayExpander,
        SelectionRectangleExpander
    ];

    private void OnSectionExpanderChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading || sender is not Expander expander || expander.Tag is not string key)
            return;

        if (expander.IsExpanded)
            _collapsedSections.Remove(key);
        else
            _collapsedSections.Add(key);
    }

    private static void UpdateSwatch(WpfButton swatch, string colorText)
    {
        try
        {
            if (WpfColorConverter.ConvertFromString(colorText) is WpfColor color)
            {
                swatch.Background = new SolidColorBrush(color);
            }
        }
        catch
        {
        }
    }

    private static WpfColor ParseWpfColor(string? text, WpfColor fallback)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            try
            {
                if (WpfColorConverter.ConvertFromString(text.Trim()) is WpfColor c)
                    return c;
            }
            catch
            {
            }
        }
        return fallback;
    }

    private static string NormalizeHex(string? text, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            try
            {
                if (WpfColorConverter.ConvertFromString(text.Trim()) is WpfColor c)
                    return $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
            }
            catch
            {
            }
        }
        return fallback;
    }

    private static (double H, double V) ParsePadding(string? padding)
    {
        if (!string.IsNullOrWhiteSpace(padding))
        {
            var parts = padding.Split(',');
            if (parts.Length >= 2 &&
                double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) &&
                double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            {
                return (h, v);
            }
            if (parts.Length == 1 &&
                double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var single))
            {
                return (single, single);
            }
        }
        return (14, 10);
    }

    private void OnExportSettingsClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Kashaf Settings",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            FileName = "kashaf-settings.json",
            DefaultExt = ".json"
        };

        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            var current = BuildSettingsFromUi();
            SettingsService.ExportTo(dlg.FileName, current);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"Failed to export settings: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnImportSettingsClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import Kashaf Settings",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = ".json"
        };

        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            var imported = SettingsService.ImportFrom(dlg.FileName);
            LoadFromSettings(imported);
            _onSave(imported);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"Failed to import settings: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnLlamaServerStateChanged(LlamaServerState state, string message)
    {
        Dispatcher.BeginInvoke(() => UpdateLlamaServerStatus(state, message));
    }

    private void UpdateLlamaServerStatus(LlamaServerState state, string message)
    {
        if (LlamaStatusText is null || LlamaToggleServerButton is null || LlamaStatusBadge is null)
            return;

        LlamaStatusText.Text = message;
        LlamaToggleServerButton.Content = state is LlamaServerState.Running or LlamaServerState.Starting
            ? "Stop Server"
            : "Start Server";

        LlamaStatusBadge.Background = state switch
        {
            LlamaServerState.Running => new SolidColorBrush(WpfColor.FromArgb(0x33, 0x10, 0xB9, 0x81)),
            LlamaServerState.Starting => new SolidColorBrush(WpfColor.FromArgb(0x33, 0xF5, 0x9E, 0x0B)),
            LlamaServerState.Error => new SolidColorBrush(WpfColor.FromArgb(0x33, 0xEF, 0x44, 0x44)),
            _ => new SolidColorBrush(WpfColor.FromArgb(0x22, 0x80, 0x80, 0x80))
        };
    }

    private void OnBrowseLlamaExeClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select llama-server.exe",
            Filter = "Executable (*.exe)|*.exe|All files (*.*)|*.*",
            DefaultExt = ".exe"
        };
        if (dlg.ShowDialog(this) == true)
            LlamaExePathBox.Text = dlg.FileName;
    }

    private void OnBrowseLlamaModelClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select GGUF Model File",
            Filter = "GGUF Models (*.gguf)|*.gguf|All files (*.*)|*.*",
            DefaultExt = ".gguf"
        };
        if (dlg.ShowDialog(this) == true)
            LlamaModelPathBox.Text = dlg.FileName;
    }

    private async void OnLlamaToggleServerClick(object sender, RoutedEventArgs e)
    {
        if (_llamaServerService is null)
            return;

        if (_llamaServerService.State is LlamaServerState.Running or LlamaServerState.Starting)
        {
            _llamaServerService.Stop();
            return;
        }

        var settings = BuildSettingsFromUi();
        LocalLlmUrlBox.Text = $"http://127.0.0.1:{settings.LlamaPort}/v1";
        settings.LocalLlmBaseUrl = LocalLlmUrlBox.Text;
        _onSave(settings);

        await _llamaServerService.StartAsync(settings);
    }

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow(_getAvailableUpdate?.Invoke(), _onQuit) { Owner = this };
        about.ShowDialog();
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        _onSave(BuildSettingsFromUi());
    }

    private void OnRestartAsAdminClick(object sender, RoutedEventArgs e)
    {
        _onSave(BuildSettingsFromUi());
        _onRestartAsAdmin();
    }

    private void OnQuitClick(object sender, RoutedEventArgs e)
    {
        _onSave(BuildSettingsFromUi());
        _onQuit();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e) => CancelRecording();

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        StopPickAppTimer();
        CancelRecording();
        if (!_allowClose)
        {
            _onHidden?.Invoke(this);
            e.Cancel = true;
            Hide();
        }
    }
}
