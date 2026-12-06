using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Ocri.Models;
using Ocri.Services;
using WpfFonts = System.Windows.Media.Fonts;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace Ocri.Views;

public partial class SettingsWindow : Window
{
    private sealed record LanguageChoice(string Code, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record ThemeChoice(WidgetTheme Theme)
    {
        public override string ToString() => Theme.Name;
    }

    private sealed record PositionChoice(PopupPositionOption Option, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record FontChoice(string Name, bool IsGoogleFont)
    {
        public override string ToString() => IsGoogleFont ? $"{Name} (Google Font)" : Name;
    }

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
    private bool _isLoading;
    private bool _isRecording;
    private List<int> _selectedTriggerKeys = [TriggerKeyHelper.VK_SHIFT];
    private readonly HashSet<int> _recordingHeldKeys = [];
    private List<int> _recordingPeakKeys = [];
    private CancellationTokenSource? _fontDownloadCts;

    private readonly Action<AppSettings> _onSave;
    private readonly Action<bool> _onRecordingChanged;
    private readonly Action _onRestartAsAdmin;
    private readonly Action _onQuit;

    public SettingsWindow(
        AppSettings currentSettings,
        IReadOnlyList<(string Tag, string DisplayName)> ocrLanguages,
        Action<AppSettings> onSave,
        Action<bool> onRecordingChanged,
        Action onRestartAsAdmin,
        Action onQuit)
    {
        InitializeComponent();

        _onSave = onSave;
        _onRecordingChanged = onRecordingChanged;
        _onRestartAsAdmin = onRestartAsAdmin;
        _onQuit = onQuit;

        if (ElevationService.IsAdministrator())
        {
            AdminButton.Content = "Admin Active";
            AdminButton.IsEnabled = false;
        }

        TargetLanguageCombo.ItemsSource = TargetLanguages;
        PopupPositionCombo.ItemsSource = PositionChoices;
        FontWeightCombo.ItemsSource = FontWeightsList;

        var ocrChoices = ocrLanguages
            .Select(l => new LanguageChoice(l.Tag, $"{l.DisplayName} ({l.Tag})"))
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

        LoadFromSettings(currentSettings);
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

            MinDragSlider.Value = Math.Clamp(settings.MinDragDistance, 8, 60);
            PopupDurationSlider.Value = Math.Clamp(settings.PopupDurationSeconds, 0, 30);

            var themeChoices = WidgetThemeRegistry.GetAllThemes()
                .Select(t => new ThemeChoice(t))
                .ToList();
            WidgetStyleCombo.ItemsSource = themeChoices;
            WidgetStyleCombo.SelectedItem = themeChoices.FirstOrDefault(
                x => string.Equals(x.Theme.Id, settings.WidgetStyleId, StringComparison.OrdinalIgnoreCase))
                ?? themeChoices[0];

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

            ShowOriginalCheckBox.IsChecked = settings.ShowOriginalText;
            ShowShadowCheckBox.IsChecked = settings.ShowWidgetShadow;
            AutoCopyCheckBox.IsChecked = settings.AutoCopyTranslation;
            StartWithWindowsCheckBox.IsChecked = settings.StartWithWindows;

            FontStatusText.Visibility = Visibility.Collapsed;
            UpdateSliderLabels();
        }
        finally
        {
            _isLoading = false;
        }

        UpdatePreview();
    }

    public void ForceClose()
    {
        _fontDownloadCts?.Cancel();
        CancelRecording();
        _allowClose = true;
        Close();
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

    private void OnFontSizeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderLabels();
        if (!_isLoading)
            UpdatePreview();
    }

    private void OnAppearanceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoading)
            UpdatePreview();
    }

    private void OnCheckPreviewChanged(object sender, RoutedEventArgs e)
    {
        if (!_isLoading)
            UpdatePreview();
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
        if (MinDragValueText is not null)
            MinDragValueText.Text = $"{(int)MinDragSlider.Value} px";

        if (PopupDurationValueText is not null)
        {
            var sec = (int)PopupDurationSlider.Value;
            PopupDurationValueText.Text = sec == 0 ? "Manual" : $"{sec} s";
        }

        if (FontSizeValueText is not null)
            FontSizeValueText.Text = $"{(int)FontSizeSlider.Value} pt";
    }

    private void UpdatePreview()
    {
        if (PreviewCard is null)
            return;

        var theme = (WidgetStyleCombo.SelectedItem as ThemeChoice)?.Theme ?? WidgetThemeRegistry.BuiltInThemes[0];
        var fontFamily = (FontFamilyCombo.SelectedItem as FontChoice)?.Name ?? "Segoe UI";
        var fontWeight = FontWeightCombo.SelectedItem as string ?? "Medium";
        var fontSize = (int)FontSizeSlider.Value;
        var showOriginal = ShowOriginalCheckBox.IsChecked != false;
        var showShadow = ShowShadowCheckBox.IsChecked != false;
        var targetLang = (TargetLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "ar";
        var isRtl = RtlLanguages.Contains(targetLang);

        PreviewCard.ApplyStyle(theme, fontFamily, fontSize, fontWeight, showOriginal, showShadow);
        if (isRtl)
            PreviewCard.SetContent("Adventure", "مغامرة", isRtl: true, canRefresh: true);
        else
            PreviewCard.SetContent("Hello world", "Sample translation preview", isRtl: false, canRefresh: true);
    }

    private AppSettings BuildSettingsFromUi()
    {
        CancelRecording();
        return new AppSettings
        {
            IsEnabled = EnabledCheckBox.IsChecked == true,
            TriggerVirtualKeys = _selectedTriggerKeys.Count > 0 ? [.. _selectedTriggerKeys] : [TriggerKeyHelper.VK_SHIFT],
            OcrLanguage = (OcrLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "en-US",
            TargetLanguage = (TargetLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "ar",
            MinDragDistance = (int)MinDragSlider.Value,
            PopupDurationSeconds = (int)PopupDurationSlider.Value,
            AutoCopyTranslation = AutoCopyCheckBox.IsChecked == true,
            StartWithWindows = StartWithWindowsCheckBox.IsChecked == true,
            WidgetStyleId = (WidgetStyleCombo.SelectedItem as ThemeChoice)?.Theme.Id ?? "midnight",
            PopupPosition = (PopupPositionCombo.SelectedItem as PositionChoice)?.Option ?? PopupPositionOption.CenterOverSelection,
            PopupFontFamily = (FontFamilyCombo.SelectedItem as FontChoice)?.Name ?? "Segoe UI",
            PopupFontSize = (int)FontSizeSlider.Value,
            PopupFontWeight = FontWeightCombo.SelectedItem as string ?? "Medium",
            ShowOriginalText = ShowOriginalCheckBox.IsChecked != false,
            ShowWidgetShadow = ShowShadowCheckBox.IsChecked != false
        };
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        _onSave(BuildSettingsFromUi());
        Hide();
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
        CancelRecording();
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }
    }
}
