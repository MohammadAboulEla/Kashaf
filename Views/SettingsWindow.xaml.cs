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
using Kashaf.Services.Tts;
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

    private sealed record StylePresetChoice(StylePreset Preset, bool IsSavedCustom = false, bool IsUnsavedCustom = false)
    {
        public override string ToString() => IsUnsavedCustom ? "Custom" : Preset.Name;
    }

    private sealed record DismissModeChoice(PopupDismissMode Mode, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record ProfileListItem(AppProfile Profile)
    {
        public override string ToString()
        {
            if (Profile.LinkedApps.Count == 0)
                return Profile.Name;

            var summary = Profile.LinkedApps.Count <= 2
                ? string.Join(", ", Profile.LinkedApps)
                : $"{Profile.LinkedApps[0]}, {Profile.LinkedApps[1]} +{Profile.LinkedApps.Count - 2}";
            return $"{Profile.Name}  [{summary}]";
        }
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

    private sealed record FontChoice(string Name, bool IsGoogleFont, string? DisplayOverride = null)
    {
        public override string ToString() => DisplayOverride ?? (IsGoogleFont ? $"{Name} (Google Font)" : Name);
    }

    private sealed record ProviderChoice(TranslationProviderOption Option, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record FallbackChoice(FallbackProviderOption Option, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record TtsProviderChoice(TtsProviderOption Option, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private static readonly TtsProviderChoice[] TtsProviderChoices =
    [
        new(TtsProviderOption.EdgeNeural, "Microsoft Edge Neural (Free)"),
        new(TtsProviderOption.GoogleTts, "Google Translate TTS (Free)"),
        new(TtsProviderOption.WindowsBuiltIn, "Windows Built-in (Offline)"),
        new(TtsProviderOption.CustomOpenAi, "Custom / Local (OpenAI TTS)")
    ];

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

    private static readonly DismissModeChoice[] DismissModeChoices =
    [
        new(PopupDismissMode.AfterTimer, "After timer"),
        new(PopupDismissMode.MouseMovesAway, "When mouse moves away"),
        new(PopupDismissMode.TimerOrMouseAway, "Timer or mouse away"),
        new(PopupDismissMode.ManualOnly, "Manual only (Close / Esc)")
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
    private bool _isCustomStylePreset;
    private List<StylePreset> _savedStylePresets = [];
    private string _lastStylePresetId = "midnight";
    private List<AppProfile> _profiles = [];
    private string _editingProfileId = ProfileRegistry.DefaultProfileId;
    private readonly HashSet<string> _collapsedSections = new(StringComparer.OrdinalIgnoreCase);
    private Rect? _lastNormalBounds;
    private List<int> _selectedTriggerKeys = [TriggerKeyHelper.VK_SHIFT];
    private readonly HashSet<int> _recordingHeldKeys = [];
    private List<int> _recordingPeakKeys = [];
    private CancellationTokenSource? _fontDownloadCts;
    private DispatcherTimer? _pickAppTimer;
    private int _pickCountdownSeconds;
    private DispatcherTimer? _pickProfileAppTimer;
    private int _pickProfileCountdownSeconds;

    private readonly Action<AppSettings> _onSave;
    private readonly Action<bool> _onRecordingChanged;
    private readonly Action _onRestartAsAdmin;
    private readonly Action _onQuit;
    private readonly Action<SettingsWindow>? _onHidden;
    private readonly Func<UpdateInfo?>? _getAvailableUpdate;
    private readonly LlamaServerService? _llamaServerService;
    private readonly TtsService? _ttsService;

    public SettingsWindow(
        AppSettings currentSettings,
        IReadOnlyList<(string Tag, string DisplayName)> ocrLanguages,
        Action<AppSettings> onSave,
        Action<bool> onRecordingChanged,
        Action onRestartAsAdmin,
        Action onQuit,
        Action<SettingsWindow>? onHidden = null,
        Func<UpdateInfo?>? getAvailableUpdate = null,
        LlamaServerService? llamaServerService = null,
        TtsService? ttsService = null)
    {
        InitializeComponent();

        _onSave = onSave;
        _onRecordingChanged = onRecordingChanged;
        _onRestartAsAdmin = onRestartAsAdmin;
        _onQuit = onQuit;
        _onHidden = onHidden;
        _getAvailableUpdate = getAvailableUpdate;
        _llamaServerService = llamaServerService;
        _ttsService = ttsService;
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
        TtsProviderCombo.ItemsSource = TtsProviderChoices;
        PopupPositionCombo.ItemsSource = PositionChoices;
        TextAlignCombo.ItemsSource = TextAlignChoices;
        DismissModeCombo.ItemsSource = DismissModeChoices;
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

        var uiFontChoices = new List<FontChoice>
        {
            new(GoogleFontService.SystemDefaultFontName, false, GoogleFontService.SystemDefaultFontName)
        };
        uiFontChoices.AddRange(fontChoices);
        UiFontCombo.ItemsSource = uiFontChoices;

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

            _savedStylePresets = settings.SavedStylePresets?.ToList() ?? [];
            _profiles = (settings.Profiles is { Count: > 0 } ? settings.Profiles : [ProfileRegistry.CreateDefaultProfile(), ProfileRegistry.CreatePetitPlanetProfile()])
                .Select(p =>
                {
                    var copy = p.Clone(p.Id, p.Name);
                    copy.IsBuiltIn = p.IsBuiltIn;
                    return copy;
                })
                .ToList();

            var activeProfile = _profiles.FirstOrDefault(
                p => string.Equals(p.Id, settings.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                ?? _profiles[0];
            _editingProfileId = activeProfile.Id;

            LocalLlmUrlBox.Text = settings.LocalLlmBaseUrl;
            LocalLlmModelBox.Text = settings.LocalLlmModel;
            LlamaExePathBox.Text = settings.LlamaServerExePath;
            LlamaModelPathBox.Text = settings.LlamaModelPath;
            LlamaPortBox.Text = settings.LlamaPort.ToString(CultureInfo.InvariantCulture);
            LlamaGpuLayersBox.Text = settings.LlamaGpuLayers.ToString(CultureInfo.InvariantCulture);
            LlamaCtxSizeBox.Text = settings.LlamaCtxSize.ToString(CultureInfo.InvariantCulture);
            LlamaExtraArgsBox.Text = settings.LlamaExtraArgs;
            LlamaAutoStartCheckBox.IsChecked = settings.LlamaAutoStart;

            TtsProviderCombo.SelectedItem = TtsProviderChoices.FirstOrDefault(x => x.Option == settings.TtsProvider)
                ?? TtsProviderChoices[0];
            TtsSpeedSlider.Value = Math.Clamp(settings.TtsSpeed, 0.5, 2.0);
            TtsVolumeSlider.Value = Math.Clamp(settings.TtsVolume, 0, 100);
            CustomTtsUrlBox.Text = settings.CustomTtsBaseUrl;
            CustomTtsApiKeyBox.Text = settings.CustomTtsApiKey;
            CustomTtsModelBox.Text = settings.CustomTtsModel;
            CustomTtsVoiceBox.Text = settings.CustomTtsVoice;
            RebuildTtsVoiceCombos(settings.TtsOriginalVoice, settings.TtsTranslatedVoice);
            UpdateTtsPanelsVisibility();

            StartWithWindowsCheckBox.IsChecked = settings.StartWithWindows;
            StartMinimizedCheckBox.IsChecked = settings.StartMinimizedToTray;
            NotifyOnUpdateCheckBox.IsChecked = settings.NotifyOnUpdate;

            var uiFontItems = (IReadOnlyList<FontChoice>)UiFontCombo.ItemsSource;
            UiFontCombo.SelectedItem = uiFontItems.FirstOrDefault(
                f => string.Equals(f.Name, settings.UiFontFamily, StringComparison.OrdinalIgnoreCase))
                ?? uiFontItems[0];
            ShowInScreenCaptureCheckBox.IsChecked = settings.ShowInScreenCapture;
            AutoSwitchProfilesCheckBox.IsChecked = settings.AutoSwitchProfiles;
            UpdateAutoSwitchBadge();

            AppScopeModeCombo.SelectedItem = AppScopeChoices.FirstOrDefault(x => x.Mode == settings.AppScopeMode)
                ?? AppScopeChoices[0];
            ScopedAppsListBox.Items.Clear();
            foreach (var app in settings.ScopedApps)
                ScopedAppsListBox.Items.Add(app);
            UpdateScopedAppsPanelState();

            RebuildProfileSelectors(_editingProfileId);
            LoadProfileIntoUi(activeProfile);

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

    private void LoadProfileIntoUi(AppProfile profile)
    {
        _selectedTriggerKeys = profile.TriggerVirtualKeys is { Count: > 0 }
            ? [.. profile.TriggerVirtualKeys]
            : [TriggerKeyHelper.VK_SHIFT];
        ShortcutDisplayBox.Text = TriggerKeyHelper.Format(_selectedTriggerKeys);

        var ocrItems = (IReadOnlyList<LanguageChoice>)OcrLanguageCombo.ItemsSource;
        OcrLanguageCombo.SelectedItem = ocrItems.FirstOrDefault(
            x => string.Equals(x.Code, profile.OcrLanguage, StringComparison.OrdinalIgnoreCase))
            ?? ocrItems[0];

        TargetLanguageCombo.SelectedItem = TargetLanguages.FirstOrDefault(
            x => string.Equals(x.Code, profile.TargetLanguage, StringComparison.OrdinalIgnoreCase))
            ?? TargetLanguages[0];

        TranslationProviderCombo.SelectedItem = ProviderChoices.FirstOrDefault(x => x.Option == profile.TranslationProvider)
            ?? ProviderChoices[0];
        FallbackProviderCombo.SelectedItem = FallbackChoices.FirstOrDefault(x => x.Option == profile.FallbackProvider)
            ?? FallbackChoices[0];
        LocalLlmTempBox.Text = profile.LocalLlmTemperature.ToString("0.##", CultureInfo.InvariantCulture);
        LocalLlmPromptBox.Text = profile.LocalLlmSystemPrompt;
        UpdateLocalLlmPanelVisibility();

        MinDragSlider.Value = Math.Clamp(profile.MinDragDistance, 8, 60);
        RequireVisibleCursorCheckBox.IsChecked = profile.RequireVisibleCursor;
        AutoCopyCheckBox.IsChecked = profile.AutoCopyTranslation;
        ClickPopupToSpeakCheckBox.IsChecked = profile.ClickPopupToSpeak;

        DismissModeCombo.SelectedItem = DismissModeChoices.FirstOrDefault(x => x.Mode == profile.DismissMode)
            ?? DismissModeChoices[0];
        PopupDurationSlider.Value = Math.Clamp(profile.PopupDurationSeconds <= 0 ? 6 : profile.PopupDurationSeconds, 1, 30);
        AutoHideMouseDistanceSlider.Value = Math.Clamp(profile.AutoHideMouseDistance, 60, 600);
        UpdateDismissModePanels();

        _isCustomStylePreset = profile.CustomTheme is not null || profile.CustomSelectionStyle is not null;
        _lastStylePresetId = string.IsNullOrWhiteSpace(profile.StylePresetId) ? "midnight" : profile.StylePresetId;
        RebuildStylePresetCombo(_lastStylePresetId, includeUnsavedCustom: _isCustomStylePreset);

        var basePreset = StylePresetRegistry.GetById(_lastStylePresetId, _savedStylePresets);
        var activeTheme = profile.CustomTheme ?? basePreset.Widget;
        var activeSelection = profile.CustomSelectionStyle ?? basePreset.Selection;

        MaxWidthSlider.Value = Math.Clamp(profile.PopupMaxWidth, 260, 720);
        PopulateDesignControlsFromTheme(activeTheme);
        PopulateSelectionControls(activeSelection);

        PopupPositionCombo.SelectedItem = PositionChoices.FirstOrDefault(x => x.Option == profile.PopupPosition)
            ?? PositionChoices[0];

        var fontItems = (IReadOnlyList<FontChoice>)FontFamilyCombo.ItemsSource;
        FontFamilyCombo.SelectedItem = fontItems.FirstOrDefault(
            f => string.Equals(f.Name, profile.PopupFontFamily, StringComparison.OrdinalIgnoreCase))
            ?? fontItems.FirstOrDefault(f => string.Equals(f.Name, "Segoe UI", StringComparison.OrdinalIgnoreCase))
            ?? fontItems.FirstOrDefault();

        FontWeightCombo.SelectedItem = FontWeightsList.FirstOrDefault(
            w => string.Equals(w, profile.PopupFontWeight, StringComparison.OrdinalIgnoreCase))
            ?? "Medium";

        FontSizeSlider.Value = Math.Clamp(profile.PopupFontSize, 12, 28);
        LineHeightSlider.Value = Math.Clamp(profile.PopupLineHeight, 1.0, 2.2);
        TextAlignCombo.SelectedItem = TextAlignChoices.FirstOrDefault(x => x.Option == profile.PopupTextAlignment)
            ?? TextAlignChoices[0];
        CoverSelectedAreaCheckBox.IsChecked = profile.CoverSelectedArea;
        UseSmartColorsCheckBox.IsChecked = profile.UseSmartColors;
        PreserveHighlightColorsCheckBox.IsChecked = profile.PreserveHighlightColors;
        UpdateSmartColorsFieldState();
        ShowOriginalCheckBox.IsChecked = profile.ShowOriginalText;
        ShowShadowCheckBox.IsChecked = profile.ShowWidgetShadow;
        ShadowOptionsPanel.IsEnabled = profile.ShowWidgetShadow;

        ProfileDescriptionBox.Text = profile.Description;
        ProfileLinkedAppsListBox.Items.Clear();
        foreach (var app in profile.LinkedApps)
            ProfileLinkedAppsListBox.Items.Add(app);

        FontStatusText.Visibility = Visibility.Collapsed;
        UpdateSliderLabels();
        UpdateProfileButtonsState(profile);

        if (GoogleFontService.IsGoogleFont(profile.PopupFontFamily) &&
            !GoogleFontService.IsSystemFontInstalled(profile.PopupFontFamily) &&
            !GoogleFontService.HasCachedFont(profile.PopupFontFamily))
        {
            _ = EnsurePreviewFontDownloadedAsync(profile.PopupFontFamily);
        }
    }

    private void SaveUiToProfile(AppProfile profile)
    {
        profile.TriggerVirtualKeys = _selectedTriggerKeys.Count > 0 ? [.. _selectedTriggerKeys] : [TriggerKeyHelper.VK_SHIFT];
        profile.MinDragDistance = (int)MinDragSlider.Value;
        profile.RequireVisibleCursor = RequireVisibleCursorCheckBox.IsChecked != false;
        profile.AutoCopyTranslation = AutoCopyCheckBox.IsChecked == true;
        profile.ClickPopupToSpeak = ClickPopupToSpeakCheckBox.IsChecked != false;

        profile.OcrLanguage = (OcrLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "en-US";
        profile.TargetLanguage = (TargetLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "ar";
        profile.TranslationProvider = (TranslationProviderCombo.SelectedItem as ProviderChoice)?.Option ?? TranslationProviderOption.Bing;
        profile.FallbackProvider = (FallbackProviderCombo.SelectedItem as FallbackChoice)?.Option ?? FallbackProviderOption.Microsoft;
        profile.LocalLlmTemperature = double.TryParse(LocalLlmTempBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedTemp)
            ? Math.Clamp(parsedTemp, 0.0, 2.0)
            : 0.1;
        profile.LocalLlmSystemPrompt = string.IsNullOrWhiteSpace(LocalLlmPromptBox.Text)
            ? "You are a professional translator. Translate the user's text into natural, concise {target}. Output only the translation with no explanation."
            : LocalLlmPromptBox.Text.Trim();

        profile.StylePresetId = (WidgetStyleCombo.SelectedItem as StylePresetChoice) is { IsUnsavedCustom: false } sp
            ? sp.Preset.Id
            : _lastStylePresetId;
        profile.CustomTheme = _isCustomStylePreset ? BuildThemeFromDesignUi() : null;
        profile.CustomSelectionStyle = _isCustomStylePreset ? BuildSelectionStyleFromUi() : null;
        profile.PopupMaxWidth = (int)MaxWidthSlider.Value;
        profile.PopupPosition = (PopupPositionCombo.SelectedItem as PositionChoice)?.Option ?? PopupPositionOption.CenterOverSelection;
        profile.CoverSelectedArea = CoverSelectedAreaCheckBox.IsChecked == true;
        profile.UseSmartColors = UseSmartColorsCheckBox.IsChecked == true;
        profile.PreserveHighlightColors = PreserveHighlightColorsCheckBox.IsChecked == true;
        profile.PopupFontFamily = (FontFamilyCombo.SelectedItem as FontChoice)?.Name ?? "Segoe UI";
        profile.PopupFontSize = (int)FontSizeSlider.Value;
        profile.PopupLineHeight = Math.Round(LineHeightSlider.Value, 2);
        profile.PopupTextAlignment = (TextAlignCombo.SelectedItem as TextAlignChoice)?.Option ?? PopupTextAlignmentOption.Auto;
        profile.PopupFontWeight = FontWeightCombo.SelectedItem as string ?? "Medium";
        profile.ShowOriginalText = ShowOriginalCheckBox.IsChecked != false;
        profile.ShowWidgetShadow = ShowShadowCheckBox.IsChecked != false;

        profile.DismissMode = (DismissModeCombo.SelectedItem as DismissModeChoice)?.Mode ?? PopupDismissMode.AfterTimer;
        profile.PopupDurationSeconds = (int)PopupDurationSlider.Value;
        profile.AutoHideMouseDistance = (int)AutoHideMouseDistanceSlider.Value;

        profile.Description = ProfileDescriptionBox.Text?.Trim() ?? string.Empty;
        profile.LinkedApps = ProfileLinkedAppsListBox.Items.Cast<string>().ToList();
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
        StopPickProfileAppTimer();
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
        var baseTheme = (WidgetStyleCombo.SelectedItem as StylePresetChoice)?.Preset.Widget ?? StylePresetRegistry.BuiltInPresets[0].Widget;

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

    private void OnDismissModeChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateDismissModePanels();
    }

    private void UpdateDismissModePanels()
    {
        if (DismissModeCombo is null || PopupDurationPanel is null || AutoHideDistancePanel is null)
            return;

        var mode = (DismissModeCombo.SelectedItem as DismissModeChoice)?.Mode ?? PopupDismissMode.AfterTimer;
        PopupDurationPanel.Visibility = mode is PopupDismissMode.AfterTimer or PopupDismissMode.TimerOrMouseAway
            ? Visibility.Visible
            : Visibility.Collapsed;
        AutoHideDistancePanel.Visibility = mode is PopupDismissMode.MouseMovesAway or PopupDismissMode.TimerOrMouseAway
            ? Visibility.Visible
            : Visibility.Collapsed;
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

        if (WidgetStyleCombo.SelectedItem is StylePresetChoice choice)
        {
            if (choice.IsUnsavedCustom)
            {
                UpdateWidgetPresetButtonState();
                return;
            }

            _isLoading = true;
            try
            {
                _isCustomStylePreset = false;
                _lastStylePresetId = choice.Preset.Id;
                RebuildStylePresetCombo(choice.Preset.Id, includeUnsavedCustom: false);
                PopulateDesignControlsFromTheme(choice.Preset.Widget);
                PopulateSelectionControls(choice.Preset.Selection);
                UpdateSliderLabels();
            }
            finally
            {
                _isLoading = false;
            }
            UpdatePreview();
            UpdateSelectionPreview();
        }
    }

    private void OnSaveWidgetPresetClick(object sender, RoutedEventArgs e)
    {
        var currentSaved = _savedStylePresets.FirstOrDefault(
            p => string.Equals(p.Id, _lastStylePresetId, StringComparison.OrdinalIgnoreCase));
        var defaultName = currentSaved?.Name ?? $"Custom {_savedStylePresets.Count + 1}";
        var name = PromptPresetName("Save Style Preset", defaultName);
        if (string.IsNullOrWhiteSpace(name))
            return;

        var existingIdx = _savedStylePresets.FindIndex(
            p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        var presetId = existingIdx >= 0 ? _savedStylePresets[existingIdx].Id : $"user-{Guid.NewGuid():N}"[..16];
        var customPreset = new StylePreset
        {
            Id = presetId,
            Name = name,
            Widget = BuildThemeFromDesignUi() with { Id = presetId, Name = name },
            Selection = BuildSelectionStyleFromUi() with { Id = presetId, Name = name }
        };

        if (existingIdx >= 0)
            _savedStylePresets[existingIdx] = customPreset;
        else
            _savedStylePresets.Add(customPreset);

        _isCustomStylePreset = false;
        _lastStylePresetId = customPreset.Id;

        _isLoading = true;
        try
        {
            RebuildStylePresetCombo(customPreset.Id, includeUnsavedCustom: false);
        }
        finally
        {
            _isLoading = false;
        }
        UpdatePreview();
        UpdateSelectionPreview();
    }

    private void OnResetOrDeleteWidgetPresetClick(object sender, RoutedEventArgs e)
    {
        if (WidgetStyleCombo.SelectedItem is StylePresetChoice choice && choice.IsSavedCustom)
        {
            _savedStylePresets.RemoveAll(p => string.Equals(p.Id, choice.Preset.Id, StringComparison.OrdinalIgnoreCase));
            _isCustomStylePreset = false;
            _lastStylePresetId = StylePresetRegistry.BuiltInPresets[0].Id;

            _isLoading = true;
            try
            {
                RebuildStylePresetCombo(_lastStylePresetId, includeUnsavedCustom: false);
                var fallback = (WidgetStyleCombo.SelectedItem as StylePresetChoice)?.Preset ?? StylePresetRegistry.BuiltInPresets[0];
                PopulateDesignControlsFromTheme(fallback.Widget);
                PopulateSelectionControls(fallback.Selection);
                UpdateSliderLabels();
            }
            finally
            {
                _isLoading = false;
            }
            UpdatePreview();
            UpdateSelectionPreview();
            return;
        }

        _isLoading = true;
        try
        {
            _isCustomStylePreset = false;
            RebuildStylePresetCombo(_lastStylePresetId, includeUnsavedCustom: false);
            var target = (WidgetStyleCombo.SelectedItem as StylePresetChoice)?.Preset ?? StylePresetRegistry.BuiltInPresets[0];
            PopulateDesignControlsFromTheme(target.Widget);
            PopulateSelectionControls(target.Selection);
            MaxWidthSlider.Value = 420;
            UpdateSliderLabels();
        }
        finally
        {
            _isLoading = false;
        }
        UpdatePreview();
        UpdateSelectionPreview();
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

    private void OnSmartColorsChanged(object sender, RoutedEventArgs e)
    {
        UpdateSmartColorsFieldState();
    }

    private void UpdateSmartColorsFieldState()
    {
        if (BgColorFieldPanel is null || TranslationColorFieldPanel is null || SmartColorsOverrideHint is null)
            return;

        var smart = UseSmartColorsCheckBox.IsChecked == true;
        BgColorFieldPanel.IsEnabled = !smart;
        BgColorFieldPanel.Opacity = smart ? 0.45 : 1.0;
        TranslationColorFieldPanel.IsEnabled = !smart;
        TranslationColorFieldPanel.Opacity = smart ? 0.45 : 1.0;
        SmartColorsOverrideHint.Visibility = smart ? Visibility.Visible : Visibility.Collapsed;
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
        var picker = new ColorPickerWindow(current) { Owner = this };
        if (picker.ShowDialog() != true)
            return;

        var picked = picker.SelectedColor;
        if (tag is "Bg" or "SelFill" or "SelBorder")
        {
            targetBox.Text = $"#{picked.R:X2}{picked.G:X2}{picked.B:X2}";
        }
        else
        {
            // Preserve existing alpha if the user had an #AARRGGBB value.
            var alpha = current.A == 0 ? (byte)255 : current.A;
            targetBox.Text = $"#{alpha:X2}{picked.R:X2}{picked.G:X2}{picked.B:X2}";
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

        if (GoogleFontService.IsSystemFontInstalled(choice.Name) ||
            GoogleFontService.HasCachedFont(choice.Name))
        {
            FontStatusText.Visibility = Visibility.Collapsed;
            return;
        }

        await EnsurePreviewFontDownloadedAsync(choice.Name);
    }

    private async Task EnsurePreviewFontDownloadedAsync(string fontName)
    {
        _fontDownloadCts?.Cancel();
        _fontDownloadCts?.Dispose();
        _fontDownloadCts = new CancellationTokenSource();
        var ct = _fontDownloadCts.Token;

        FontStatusText.Text = $"Downloading {fontName} from Google Fonts...";
        FontStatusText.Visibility = Visibility.Visible;

        try
        {
            var ok = await GoogleFontService.EnsureDownloadedAsync(fontName, ct);
            if (!ct.IsCancellationRequested)
            {
                FontStatusText.Text = ok ? $"{fontName} ready." : $"Failed to download {fontName}.";
                UpdatePreview();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            if (!ct.IsCancellationRequested)
                FontStatusText.Text = $"Failed to download {fontName}.";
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

        if (TtsSpeedValueText is not null)
            TtsSpeedValueText.Text = $"{TtsSpeedSlider.Value:0.0}x";

        if (TtsVolumeValueText is not null)
            TtsVolumeValueText.Text = $"{(int)TtsVolumeSlider.Value}%";

        if (SelectionBorderWidthValueText is not null)
            SelectionBorderWidthValueText.Text = $"{SelectionBorderWidthSlider.Value:0.#} px";

        if (SelectionCornerRadiusValueText is not null)
            SelectionCornerRadiusValueText.Text = $"{(int)SelectionCornerRadiusSlider.Value} px";
    }

    private void UpdatePreview()
    {
        if (!IsInitialized || PreviewCard is null)
            return;

        var theme = _isCustomStylePreset
            ? BuildThemeFromDesignUi()
            : ((WidgetStyleCombo.SelectedItem as StylePresetChoice)?.Preset.Widget ?? StylePresetRegistry.BuiltInPresets[0].Widget);

        var options = new WidgetAppearanceOptions
        {
            Theme = theme,
            FontFamily = (FontFamilyCombo.SelectedItem as FontChoice)?.Name ?? "Segoe UI",
            FontSize = (int)FontSizeSlider.Value,
            FontWeight = FontWeightCombo.SelectedItem as string ?? "Medium",
            LineHeightMultiplier = LineHeightSlider.Value,
            TextAlignment = (TextAlignCombo.SelectedItem as TextAlignChoice)?.Option ?? PopupTextAlignmentOption.Auto,
            ShowOriginalText = ShowOriginalCheckBox.IsChecked != false,
            ShowShadow = ShowShadowCheckBox.IsChecked != false,
            MaxWidth = (int)MaxWidthSlider.Value
        };

        var targetLang = (TargetLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "ar";
        var isRtl = RtlLanguages.Contains(targetLang);

        PreviewCard.MaxWidth = options.MaxWidth;
        PreviewCard.ApplyAppearance(options);
        if (isRtl)
            PreviewCard.SetContent("Adventure", "مغامرة", isRtl: true, canRefresh: true, detectedCentered: true);
        else
            PreviewCard.SetContent("Hello world", "Sample translation preview", isRtl: false, canRefresh: true, detectedCentered: true);
    }

    private AppSettings BuildSettingsFromUi()
    {
        CancelRecording();
        var currentProfile = _profiles.FirstOrDefault(
            p => string.Equals(p.Id, _editingProfileId, StringComparison.OrdinalIgnoreCase))
            ?? _profiles.FirstOrDefault();
        if (currentProfile is not null)
            SaveUiToProfile(currentProfile);

        var settings = new AppSettings
        {
            IsEnabled = EnabledCheckBox.IsChecked == true,
            LocalLlmBaseUrl = string.IsNullOrWhiteSpace(LocalLlmUrlBox.Text) ? "http://127.0.0.1:8080/v1" : LocalLlmUrlBox.Text.Trim(),
            LocalLlmModel = string.IsNullOrWhiteSpace(LocalLlmModelBox.Text) ? "local-model" : LocalLlmModelBox.Text.Trim(),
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
            TtsProvider = (TtsProviderCombo.SelectedItem as TtsProviderChoice)?.Option ?? TtsProviderOption.EdgeNeural,
            TtsOriginalVoice = (TtsOriginalVoiceCombo.SelectedItem as TtsVoiceChoice)?.VoiceId ?? string.Empty,
            TtsTranslatedVoice = (TtsTranslatedVoiceCombo.SelectedItem as TtsVoiceChoice)?.VoiceId ?? string.Empty,
            TtsSpeed = Math.Round(TtsSpeedSlider.Value, 2),
            TtsVolume = (int)TtsVolumeSlider.Value,
            CustomTtsBaseUrl = string.IsNullOrWhiteSpace(CustomTtsUrlBox.Text) ? "http://127.0.0.1:8880/v1" : CustomTtsUrlBox.Text.Trim(),
            CustomTtsApiKey = CustomTtsApiKeyBox.Text?.Trim() ?? string.Empty,
            CustomTtsModel = string.IsNullOrWhiteSpace(CustomTtsModelBox.Text) ? "kokoro" : CustomTtsModelBox.Text.Trim(),
            CustomTtsVoice = string.IsNullOrWhiteSpace(CustomTtsVoiceBox.Text) ? "af_heart" : CustomTtsVoiceBox.Text.Trim(),
            StartWithWindows = StartWithWindowsCheckBox.IsChecked == true,
            StartMinimizedToTray = StartMinimizedCheckBox.IsChecked == true,
            NotifyOnUpdate = NotifyOnUpdateCheckBox.IsChecked == true,
            UiFontFamily = (UiFontCombo.SelectedItem as FontChoice)?.Name ?? GoogleFontService.SystemDefaultFontName,
            ShowInScreenCapture = ShowInScreenCaptureCheckBox.IsChecked == true,
            AppScopeMode = (AppScopeModeCombo.SelectedItem as AppScopeChoice)?.Mode ?? TargetScopeMode.AllApps,
            ScopedApps = ScopedAppsListBox.Items.Cast<string>().ToList(),
            SavedStylePresets = [.. _savedStylePresets],
            ActiveProfileId = currentProfile?.Id ?? ProfileRegistry.DefaultProfileId,
            AutoSwitchProfiles = AutoSwitchProfilesCheckBox.IsChecked != false,
            Profiles = _profiles.Select(p =>
            {
                var copy = p.Clone(p.Id, p.Name);
                copy.IsBuiltIn = p.IsBuiltIn;
                return copy;
            }).ToList(),
            CollapsedSections = _collapsedSections.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList()
        };
        currentProfile?.ApplyToSettings(settings);
        CaptureBoundsInto(settings);
        return settings;
    }

    private async void OnUiFontChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || UiFontCombo.SelectedItem is not FontChoice choice)
            return;

        System.Windows.Application.Current.Resources["AppUiFontFamily"] = GoogleFontService.ResolveFontFamily(choice.Name);

        if (choice.IsGoogleFont &&
            !GoogleFontService.IsSystemFontInstalled(choice.Name) &&
            !GoogleFontService.HasCachedFont(choice.Name))
        {
            if (await GoogleFontService.EnsureDownloadedAsync(choice.Name))
            {
                if (UiFontCombo.SelectedItem is FontChoice current &&
                    string.Equals(current.Name, choice.Name, StringComparison.OrdinalIgnoreCase))
                {
                    System.Windows.Application.Current.Resources["AppUiFontFamily"] = GoogleFontService.ResolveFontFamily(choice.Name);
                }
            }
        }
    }

    private void OnTtsProviderChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading)
            return;

        RebuildTtsVoiceCombos(string.Empty, string.Empty);
        UpdateTtsPanelsVisibility();
    }

    private void OnTtsSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateSliderLabels();

    private void RebuildTtsVoiceCombos(string? originalVoiceId, string? translatedVoiceId)
    {
        if (TtsOriginalVoiceCombo is null || TtsTranslatedVoiceCombo is null)
            return;

        var provider = (TtsProviderCombo.SelectedItem as TtsProviderChoice)?.Option ?? TtsProviderOption.EdgeNeural;
        var choices = new List<TtsVoiceChoice> { new(string.Empty, "Auto (Match Language)") };

        if (provider == TtsProviderOption.EdgeNeural)
            choices.AddRange(EdgeNeuralTtsProvider.CuratedVoices);
        else if (provider == TtsProviderOption.WindowsBuiltIn)
            choices.AddRange(WindowsTtsProvider.GetInstalledVoices());

        TtsOriginalVoiceCombo.ItemsSource = choices;
        TtsTranslatedVoiceCombo.ItemsSource = choices;

        TtsOriginalVoiceCombo.SelectedItem = choices.FirstOrDefault(
            c => string.Equals(c.VoiceId, originalVoiceId, StringComparison.OrdinalIgnoreCase)) ?? choices[0];
        TtsTranslatedVoiceCombo.SelectedItem = choices.FirstOrDefault(
            c => string.Equals(c.VoiceId, translatedVoiceId, StringComparison.OrdinalIgnoreCase)) ?? choices[0];
    }

    private void UpdateTtsPanelsVisibility()
    {
        if (TtsVoicesPanel is null || CustomTtsPanel is null)
            return;

        var provider = (TtsProviderCombo.SelectedItem as TtsProviderChoice)?.Option ?? TtsProviderOption.EdgeNeural;
        TtsVoicesPanel.Visibility = provider is TtsProviderOption.EdgeNeural or TtsProviderOption.WindowsBuiltIn
            ? Visibility.Visible
            : Visibility.Collapsed;
        CustomTtsPanel.Visibility = provider == TtsProviderOption.CustomOpenAi
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private async void OnTestTtsClick(object sender, RoutedEventArgs e)
    {
        if (_ttsService is null)
            return;

        if (_ttsService.IsSpeaking)
        {
            _ttsService.Stop();
            TestTtsButton.Content = "Test Voice";
            return;
        }

        var lang = (OcrLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "en-US";
        var testSettings = BuildSettingsFromUi();
        TestTtsButton.Content = "Playing...";
        TestTtsButton.IsEnabled = false;
        try
        {
            await _ttsService.SpeakAsync("Hello! This is a voice test.", lang, isTranslated: false, overrideSettings: testSettings);
        }
        finally
        {
            TestTtsButton.Content = "Test Voice";
            TestTtsButton.IsEnabled = true;
        }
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
        var baseStyle = (WidgetStyleCombo.SelectedItem as StylePresetChoice)?.Preset.Selection ?? StylePresetRegistry.BuiltInPresets[0].Selection;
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

        var style = _isCustomStylePreset
            ? BuildSelectionStyleFromUi()
            : ((WidgetStyleCombo.SelectedItem as StylePresetChoice)?.Preset.Selection ?? StylePresetRegistry.BuiltInPresets[0].Selection);

        SelectionPreviewRect.Fill = style.CreateFillBrush();
        SelectionPreviewRect.Stroke = style.CreateBorderBrush();
        SelectionPreviewRect.StrokeThickness = Math.Clamp(style.BorderThickness, 0, 6);
        var radius = Math.Clamp(style.CornerRadius, 0, 64);
        SelectionPreviewRect.RadiusX = radius;
        SelectionPreviewRect.RadiusY = radius;
        SelectionPreviewRect.StrokeDashArray = style.DashedBorder ? new DoubleCollection { 4, 3 } : null;
    }

    private void OnSelectionDesignChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderLabels();
        if (_isLoading)
            return;

        EnsureUnsavedCustomWidgetSelected();
        UpdateSelectionPreview();
    }

    private void OnSelectionCheckChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading)
            return;

        EnsureUnsavedCustomWidgetSelected();
        UpdateSelectionPreview();
    }

    private void OnSelectionColorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not WpfTextBox tb)
            return;

        UpdateSwatchForBox(tb);

        if (_isLoading)
            return;

        EnsureUnsavedCustomWidgetSelected();
        UpdateSelectionPreview();
    }

    private void RebuildStylePresetCombo(string? selectId, bool includeUnsavedCustom)
    {
        var choices = StylePresetRegistry.BuiltInPresets
            .Select(p => new StylePresetChoice(p))
            .Concat(_savedStylePresets.Select(p => new StylePresetChoice(p, IsSavedCustom: true)))
            .ToList();

        StylePresetChoice? target;
        if (includeUnsavedCustom)
        {
            var customChoice = new StylePresetChoice(new StylePreset { Id = "custom", Name = "Custom" }, IsUnsavedCustom: true);
            choices.Add(customChoice);
            target = customChoice;
        }
        else
        {
            target = choices.FirstOrDefault(x => string.Equals(x.Preset.Id, selectId, StringComparison.OrdinalIgnoreCase))
                ?? choices[0];
        }

        WidgetStyleCombo.ItemsSource = choices;
        WidgetStyleCombo.SelectedItem = target;
        UpdateWidgetPresetButtonState();
    }

    private void EnsureUnsavedCustomWidgetSelected()
    {
        _isCustomStylePreset = true;
        if (WidgetStyleCombo.SelectedItem is StylePresetChoice { IsUnsavedCustom: true })
            return;

        _isLoading = true;
        try
        {
            RebuildStylePresetCombo(null, includeUnsavedCustom: true);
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

        ResetOrDeleteWidgetPresetButton.Content = WidgetStyleCombo.SelectedItem is StylePresetChoice { IsSavedCustom: true }
            ? "Delete"
            : "Reset";
    }

    private void RebuildProfileSelectors(string? selectId)
    {
        var items = _profiles.Select(p => new ProfileListItem(p)).ToList();
        var selected = items.FirstOrDefault(
            x => string.Equals(x.Profile.Id, selectId, StringComparison.OrdinalIgnoreCase))
            ?? items.FirstOrDefault();

        ActiveProfileCombo.ItemsSource = items;
        ActiveProfileCombo.SelectedItem = selected;

        ProfilesListBox.ItemsSource = items;
        ProfilesListBox.SelectedItem = selected;
    }

    private void UpdateAutoSwitchBadge()
    {
        if (AutoSwitchStatusBadge is null || AutoSwitchStatusText is null)
            return;

        var enabled = AutoSwitchProfilesCheckBox.IsChecked == true;
        AutoSwitchStatusText.Text = enabled ? "Auto-Switch ON" : "Manual";
        AutoSwitchStatusBadge.Background = enabled
            ? new SolidColorBrush(WpfColor.FromArgb(0x22, 0x3B, 0x82, 0xF6))
            : new SolidColorBrush(WpfColor.FromArgb(0x18, 0x80, 0x80, 0x80));
        AutoSwitchStatusText.Foreground = enabled
            ? new SolidColorBrush(WpfColor.FromRgb(0x60, 0xA5, 0xFA))
            : new SolidColorBrush(WpfColor.FromRgb(0x9E, 0xA4, 0xB0));
    }

    private void UpdateProfileButtonsState(AppProfile? profile)
    {
        if (ResetOrDeleteProfileButton is null || profile is null)
            return;

        ResetOrDeleteProfileButton.Content = profile.IsBuiltIn ? "Reset" : "Delete";
    }

    private void OnActiveProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || ActiveProfileCombo.SelectedItem is not ProfileListItem item)
            return;

        SwitchEditingProfile(item.Profile.Id);
    }

    private void OnProfilesListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || ProfilesListBox.SelectedItem is not ProfileListItem item)
            return;

        SwitchEditingProfile(item.Profile.Id);
    }

    private void SwitchEditingProfile(string targetProfileId)
    {
        if (string.Equals(targetProfileId, _editingProfileId, StringComparison.OrdinalIgnoreCase))
            return;

        var current = _profiles.FirstOrDefault(p => string.Equals(p.Id, _editingProfileId, StringComparison.OrdinalIgnoreCase));
        if (current is not null)
            SaveUiToProfile(current);

        var next = _profiles.FirstOrDefault(p => string.Equals(p.Id, targetProfileId, StringComparison.OrdinalIgnoreCase));
        if (next is null)
            return;

        _editingProfileId = next.Id;
        _isLoading = true;
        try
        {
            RebuildProfileSelectors(_editingProfileId);
            LoadProfileIntoUi(next);
        }
        finally
        {
            _isLoading = false;
        }
        UpdatePreview();
        UpdateSelectionPreview();
    }

    private void OnNewProfileClick(object sender, RoutedEventArgs e)
    {
        var name = PromptPresetName("New Profile", $"Profile {_profiles.Count + 1}");
        if (string.IsNullOrWhiteSpace(name))
            return;

        var current = _profiles.FirstOrDefault(p => string.Equals(p.Id, _editingProfileId, StringComparison.OrdinalIgnoreCase));
        if (current is not null)
            SaveUiToProfile(current);

        var id = $"profile-{Guid.NewGuid():N}"[..18];
        var newProfile = new AppProfile
        {
            Id = id,
            Name = name.Trim(),
            Description = string.Empty,
            IsBuiltIn = false
        };
        _profiles.Add(newProfile);
        _editingProfileId = newProfile.Id;

        _isLoading = true;
        try
        {
            RebuildProfileSelectors(_editingProfileId);
            LoadProfileIntoUi(newProfile);
        }
        finally
        {
            _isLoading = false;
        }
        UpdatePreview();
        UpdateSelectionPreview();
    }

    private void OnDuplicateProfileClick(object sender, RoutedEventArgs e)
    {
        var current = _profiles.FirstOrDefault(p => string.Equals(p.Id, _editingProfileId, StringComparison.OrdinalIgnoreCase));
        if (current is null)
            return;

        SaveUiToProfile(current);
        var name = PromptPresetName("Duplicate Profile", $"{current.Name} Copy");
        if (string.IsNullOrWhiteSpace(name))
            return;

        var id = $"profile-{Guid.NewGuid():N}"[..18];
        var copy = current.Clone(id, name.Trim());
        _profiles.Add(copy);
        _editingProfileId = copy.Id;

        _isLoading = true;
        try
        {
            RebuildProfileSelectors(_editingProfileId);
            LoadProfileIntoUi(copy);
        }
        finally
        {
            _isLoading = false;
        }
        UpdatePreview();
        UpdateSelectionPreview();
    }

    private void OnRenameProfileClick(object sender, RoutedEventArgs e)
    {
        var current = _profiles.FirstOrDefault(p => string.Equals(p.Id, _editingProfileId, StringComparison.OrdinalIgnoreCase));
        if (current is null)
            return;

        var name = PromptPresetName("Rename Profile", current.Name);
        if (string.IsNullOrWhiteSpace(name))
            return;

        current.Name = name.Trim();
        _isLoading = true;
        try
        {
            RebuildProfileSelectors(_editingProfileId);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void OnResetOrDeleteProfileClick(object sender, RoutedEventArgs e)
    {
        var current = _profiles.FirstOrDefault(p => string.Equals(p.Id, _editingProfileId, StringComparison.OrdinalIgnoreCase));
        if (current is null)
            return;

        if (current.IsBuiltIn)
        {
            if (!ConfirmAction("Reset Profile", $"Reset \"{current.Name}\" to its built-in default settings?", "Reset"))
                return;

            var reset = ProfileRegistry.TryCreateBuiltIn(current.Id);
            if (reset is null)
                return;

            var idx = _profiles.IndexOf(current);
            if (idx >= 0)
                _profiles[idx] = reset;

            _isLoading = true;
            try
            {
                RebuildProfileSelectors(reset.Id);
                LoadProfileIntoUi(reset);
            }
            finally
            {
                _isLoading = false;
            }
            UpdatePreview();
            UpdateSelectionPreview();
            return;
        }

        if (_profiles.Count <= 1)
            return;

        if (!ConfirmAction("Delete Profile", $"Delete profile \"{current.Name}\"? This cannot be undone.", "Delete"))
            return;

        _profiles.Remove(current);
        var fallback = _profiles[0];
        _editingProfileId = fallback.Id;

        _isLoading = true;
        try
        {
            RebuildProfileSelectors(_editingProfileId);
            LoadProfileIntoUi(fallback);
        }
        finally
        {
            _isLoading = false;
        }
        UpdatePreview();
        UpdateSelectionPreview();
    }

    private void OnProfileDescriptionChanged(object sender, TextChangedEventArgs e)
    {
        if (_isLoading)
            return;

        var current = _profiles.FirstOrDefault(p => string.Equals(p.Id, _editingProfileId, StringComparison.OrdinalIgnoreCase));
        if (current is not null)
            current.Description = ProfileDescriptionBox.Text?.Trim() ?? string.Empty;
    }

    private void OnAutoSwitchProfilesChanged(object sender, RoutedEventArgs e)
    {
        UpdateAutoSwitchBadge();
    }

    private void OnAddProfileAppClick(object sender, RoutedEventArgs e)
    {
        AddProfileLinkedApp(ProfileAppInputBox.Text);
        ProfileAppInputBox.Clear();
    }

    private void OnRemoveProfileAppClick(object sender, RoutedEventArgs e)
    {
        if (ProfileLinkedAppsListBox.SelectedItem is not string selected)
            return;

        ProfileLinkedAppsListBox.Items.Remove(selected);
        SyncCurrentProfileLinkedApps();
    }

    private void OnPickProfileAppClick(object sender, RoutedEventArgs e)
    {
        if (_pickProfileAppTimer is not null)
        {
            StopPickProfileAppTimer();
            return;
        }

        _pickProfileCountdownSeconds = 3;
        PickProfileAppButton.Content = $"Switch ({_pickProfileCountdownSeconds}s)";
        PickProfileAppStatusText.Text = "Switch to or hover over the target game/app window...";
        PickProfileAppStatusText.Visibility = Visibility.Visible;

        _pickProfileAppTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _pickProfileAppTimer.Tick += (_, _) =>
        {
            _pickProfileCountdownSeconds--;
            if (_pickProfileCountdownSeconds > 0)
            {
                PickProfileAppButton.Content = $"Switch ({_pickProfileCountdownSeconds}s)";
                return;
            }

            StopPickProfileAppTimer();
            var exe = ForegroundAppService.GetForegroundExeName() ?? ForegroundAppService.GetCursorWindowExeName();
            var selfExe = $"{Process.GetCurrentProcess().ProcessName}.exe";
            if (!string.IsNullOrWhiteSpace(exe) && !string.Equals(exe, selfExe, StringComparison.OrdinalIgnoreCase))
            {
                AddProfileLinkedApp(exe);
                PickProfileAppStatusText.Text = $"Linked: {exe}";
                PickProfileAppStatusText.Visibility = Visibility.Visible;
            }
            else
            {
                PickProfileAppStatusText.Text = "Could not detect target app. Try typing the .exe name manually.";
                PickProfileAppStatusText.Visibility = Visibility.Visible;
            }
        };
        _pickProfileAppTimer.Start();
    }

    private void StopPickProfileAppTimer()
    {
        if (_pickProfileAppTimer is not null)
        {
            _pickProfileAppTimer.Stop();
            _pickProfileAppTimer = null;
        }
        if (PickProfileAppButton is not null)
            PickProfileAppButton.Content = "Pick App";
    }

    private void AddProfileLinkedApp(string? rawName)
    {
        var name = rawName?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return;

        foreach (string existing in ProfileLinkedAppsListBox.Items)
        {
            if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase))
                return;
        }

        ProfileLinkedAppsListBox.Items.Add(name);
        SyncCurrentProfileLinkedApps();
    }

    private void SyncCurrentProfileLinkedApps()
    {
        var current = _profiles.FirstOrDefault(p => string.Equals(p.Id, _editingProfileId, StringComparison.OrdinalIgnoreCase));
        if (current is null)
            return;

        current.LinkedApps = ProfileLinkedAppsListBox.Items.Cast<string>().ToList();
        _isLoading = true;
        try
        {
            RebuildProfileSelectors(_editingProfileId);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private bool ConfirmAction(string title, string message, string confirmLabel)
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
            MinWidth = 340,
            MaxWidth = 440
        };

        var root = new StackPanel { Margin = new Thickness(18, 16, 18, 16) };
        root.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13,
            Margin = new Thickness(0, 0, 0, 16)
        });

        var buttons = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right
        };

        var cancelBtn = new WpfButton
        {
            Content = "Cancel",
            Padding = new Thickness(14, 5, 14, 5),
            Margin = new Thickness(0, 0, 8, 0),
            IsCancel = true
        };
        var confirmBtn = new WpfButton
        {
            Content = confirmLabel,
            Padding = new Thickness(16, 5, 16, 5),
            IsDefault = true
        };
        confirmBtn.Click += (_, _) => dialog.DialogResult = true;

        buttons.Children.Add(cancelBtn);
        buttons.Children.Add(confirmBtn);
        root.Children.Add(buttons);
        dialog.Content = root;

        return dialog.ShowDialog() == true;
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
        TtsSettingsExpander,
        PopupDismissalExpander,
        AppScopeExpander,
        StartupBehaviorExpander,
        BackupRestoreExpander,
        PresetTypographyExpander,
        ShapeSpacingExpander,
        ColorsExpander,
        EffectsDisplayExpander,
        SelectionRectangleExpander,
        ProfileManagementExpander,
        ProfileNotesExpander,
        ProfileAutoSwitchExpander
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
        StopPickProfileAppTimer();
        CancelRecording();
        if (!_allowClose)
        {
            _onHidden?.Invoke(this);
            e.Cancel = true;
            Hide();
        }
    }
}
