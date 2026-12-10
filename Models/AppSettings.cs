namespace Kashaf.Models;

public enum TriggerKeyOption
{
    AnyShift,
    LeftShift,
    RightShift,
    LeftAlt,
    RightAlt,
    LeftCtrl
}

public enum PopupPositionOption
{
    EndPoint,
    TopRightAtEndPoint,
    TopRightAtStartPoint,
    StartPoint,
    CenterOverSelection,
    AboveSelection,
    BelowSelection
}

public enum PopupTextAlignmentOption
{
    Auto,
    Smart,
    Right,
    Center,
    Justify
}

public enum PopupDismissMode
{
    AfterTimer,
    MouseMovesAway,
    TimerOrMouseAway,
    ManualOnly
}

public enum TargetScopeMode
{
    AllApps,
    OnlyListed,
    AllExcept
}

public enum TranslationProviderOption
{
    Bing,
    Microsoft,
    Google,
    LocalLlm
}

public enum FallbackProviderOption
{
    None,
    Bing,
    Microsoft,
    Google,
    LocalLlm
}

public enum TtsProviderOption
{
    EdgeNeural,
    GoogleTts,
    WindowsBuiltIn,
    CustomOpenAi
}

public sealed class AppSettings
{
    public bool IsEnabled { get; set; } = true;
    public TriggerKeyOption TriggerKey { get; set; } = TriggerKeyOption.AnyShift;
    public List<int> TriggerVirtualKeys { get; set; } = [TriggerKeyHelper.VK_SHIFT];
    public string OcrLanguage { get; set; } = "en-US";
    public string TargetLanguage { get; set; } = "ar";
    public TranslationProviderOption TranslationProvider { get; set; } = TranslationProviderOption.Bing;
    public FallbackProviderOption FallbackProvider { get; set; } = FallbackProviderOption.Microsoft;
    public string LocalLlmBaseUrl { get; set; } = "http://127.0.0.1:8080/v1";
    public string LocalLlmModel { get; set; } = "local-model";
    public string LocalLlmSystemPrompt { get; set; } = "You are a professional translator. Translate the user's text into natural, concise {target}. Output only the translation with no explanation.";
    public double LocalLlmTemperature { get; set; } = 0.1;
    public string LlamaServerExePath { get; set; } = string.Empty;
    public string LlamaModelPath { get; set; } = string.Empty;
    public int LlamaPort { get; set; } = 8080;
    public int LlamaGpuLayers { get; set; } = 99;
    public int LlamaCtxSize { get; set; } = 4096;
    public string LlamaExtraArgs { get; set; } = string.Empty;
    public bool LlamaAutoStart { get; set; } = false;
    public TtsProviderOption TtsProvider { get; set; } = TtsProviderOption.EdgeNeural;
    public string TtsOriginalVoice { get; set; } = string.Empty;
    public string TtsTranslatedVoice { get; set; } = string.Empty;
    public double TtsSpeed { get; set; } = 1.0;
    public int TtsVolume { get; set; } = 100;
    public string CustomTtsBaseUrl { get; set; } = "http://127.0.0.1:8880/v1";
    public string CustomTtsApiKey { get; set; } = string.Empty;
    public string CustomTtsModel { get; set; } = "kokoro";
    public string CustomTtsVoice { get; set; } = "af_heart";
    public int MinDragDistance { get; set; } = 15;
    public int PopupDurationSeconds { get; set; } = 6;
    public bool AutoCopyTranslation { get; set; } = false;
    public bool ClickPopupToSpeak { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public bool StartMinimizedToTray { get; set; } = false;
    public bool AutoCheckUpdates { get; set; } = true;
    public bool NotifyOnUpdate { get; set; } = true;
    public string UiFontFamily { get; set; } = Kashaf.Services.GoogleFontService.SystemDefaultFontName;
    public string WidgetStyleId { get; set; } = "midnight";
    public WidgetTheme? CustomTheme { get; set; }
    public List<WidgetTheme> SavedWidgetThemes { get; set; } = [];
    public string SelectionStyleId { get; set; } = "ocean-blue";
    public SelectionStyle? CustomSelectionStyle { get; set; }
    public List<SelectionStyle> SavedSelectionStyles { get; set; } = [];
    public List<StylePreset> SavedStylePresets { get; set; } = [];
    public string ActiveProfileId { get; set; } = ProfileRegistry.DefaultProfileId;
    public bool AutoSwitchProfiles { get; set; } = true;
    public List<AppProfile> Profiles { get; set; } = [];
    public bool UseSmartColors { get; set; } = false;
    public bool PreserveHighlightColors { get; set; } = false;
    public int PopupMaxWidth { get; set; } = 420;
    public string PopupFontFamily { get; set; } = "Rubik";
    public int PopupFontSize { get; set; } = 17;
    public double PopupLineHeight { get; set; } = 1.35;
    public PopupTextAlignmentOption PopupTextAlignment { get; set; } = PopupTextAlignmentOption.Smart;
    public string PopupFontWeight { get; set; } = "Medium";
    public bool ShowOriginalText { get; set; } = true;
    public bool ShowWidgetShadow { get; set; } = true;
    public PopupPositionOption PopupPosition { get; set; } = PopupPositionOption.CenterOverSelection;
    public bool CoverSelectedArea { get; set; } = true;
    public PopupDismissMode? DismissMode { get; set; }
    public bool AutoHideOnMouseMove { get; set; } = false;
    public int AutoHideMouseDistance { get; set; } = 180;
    public TargetScopeMode AppScopeMode { get; set; } = TargetScopeMode.AllApps;
    public List<string> ScopedApps { get; set; } = [];
    public bool RequireVisibleCursor { get; set; } = true;
    public bool ShowInScreenCapture { get; set; } = true;
    public double? SettingsWindowLeft { get; set; }
    public double? SettingsWindowTop { get; set; }
    public double? SettingsWindowWidth { get; set; }
    public double? SettingsWindowHeight { get; set; }
    public List<string> CollapsedSections { get; set; } = [];

    public PopupDismissMode GetEffectiveDismissMode()
    {
        if (DismissMode is { } mode)
            return mode;

        if (AutoHideOnMouseMove)
            return PopupDurationSeconds > 0
                ? PopupDismissMode.TimerOrMouseAway
                : PopupDismissMode.MouseMovesAway;

        return PopupDurationSeconds > 0
            ? PopupDismissMode.AfterTimer
            : PopupDismissMode.ManualOnly;
    }

    public int GetEffectivePopupDurationSeconds()
    {
        return GetEffectiveDismissMode() switch
        {
            PopupDismissMode.AfterTimer or PopupDismissMode.TimerOrMouseAway => Math.Clamp(PopupDurationSeconds, 1, 30),
            _ => 0
        };
    }

    public bool GetEffectiveAutoHideOnMouseMove()
    {
        return GetEffectiveDismissMode() is PopupDismissMode.MouseMovesAway or PopupDismissMode.TimerOrMouseAway;
    }
}
