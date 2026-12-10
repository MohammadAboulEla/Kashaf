namespace Kashaf.Models;

public sealed class AppProfile
{
    public string Id { get; set; } = ProfileRegistry.DefaultProfileId;
    public string Name { get; set; } = "Default";
    public string Description { get; set; } = string.Empty;
    public bool IsBuiltIn { get; set; }
    public List<string> LinkedApps { get; set; } = [];

    // Capture & Shortcut
    public List<int> TriggerVirtualKeys { get; set; } = [TriggerKeyHelper.VK_SHIFT];
    public int MinDragDistance { get; set; } = 15;
    public bool RequireVisibleCursor { get; set; } = true;

    // Languages & Translator
    public string OcrLanguage { get; set; } = "en-US";
    public string TargetLanguage { get; set; } = "ar";
    public TranslationProviderOption TranslationProvider { get; set; } = TranslationProviderOption.Bing;
    public FallbackProviderOption FallbackProvider { get; set; } = FallbackProviderOption.Microsoft;
    public string LocalLlmSystemPrompt { get; set; } = "You are a professional translator. Translate the user's text into natural, concise {target}. Output only the translation with no explanation.";
    public double LocalLlmTemperature { get; set; } = 0.1;

    // Widget & Selection Appearance
    public string StylePresetId { get; set; } = "midnight";
    public WidgetTheme? CustomTheme { get; set; }
    public SelectionStyle? CustomSelectionStyle { get; set; }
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

    // Dismissal & Behavior
    public PopupDismissMode DismissMode { get; set; } = PopupDismissMode.AfterTimer;
    public int PopupDurationSeconds { get; set; } = 6;
    public int AutoHideMouseDistance { get; set; } = 180;
    public bool AutoCopyTranslation { get; set; } = false;
    public bool ClickPopupToSpeak { get; set; } = true;

    public void CopyFromSettings(AppSettings s)
    {
        TriggerVirtualKeys = s.TriggerVirtualKeys is { Count: > 0 }
            ? [.. s.TriggerVirtualKeys]
            : [TriggerKeyHelper.VK_SHIFT];
        MinDragDistance = s.MinDragDistance;
        RequireVisibleCursor = s.RequireVisibleCursor;

        OcrLanguage = s.OcrLanguage;
        TargetLanguage = s.TargetLanguage;
        TranslationProvider = s.TranslationProvider;
        FallbackProvider = s.FallbackProvider;
        LocalLlmSystemPrompt = s.LocalLlmSystemPrompt;
        LocalLlmTemperature = s.LocalLlmTemperature;

        StylePresetId = !string.IsNullOrWhiteSpace(s.WidgetStyleId) ? s.WidgetStyleId : "midnight";
        CustomTheme = s.CustomTheme is null ? null : s.CustomTheme with { };
        CustomSelectionStyle = s.CustomSelectionStyle is null ? null : s.CustomSelectionStyle with { };
        UseSmartColors = s.UseSmartColors;
        PreserveHighlightColors = s.PreserveHighlightColors;
        PopupMaxWidth = s.PopupMaxWidth;
        PopupFontFamily = s.PopupFontFamily;
        PopupFontSize = s.PopupFontSize;
        PopupLineHeight = s.PopupLineHeight;
        PopupTextAlignment = s.PopupTextAlignment;
        PopupFontWeight = s.PopupFontWeight;
        ShowOriginalText = s.ShowOriginalText;
        ShowWidgetShadow = s.ShowWidgetShadow;
        PopupPosition = s.PopupPosition;
        CoverSelectedArea = s.CoverSelectedArea;

        DismissMode = s.GetEffectiveDismissMode();
        PopupDurationSeconds = s.PopupDurationSeconds;
        AutoHideMouseDistance = s.AutoHideMouseDistance;
        AutoCopyTranslation = s.AutoCopyTranslation;
        ClickPopupToSpeak = s.ClickPopupToSpeak;
    }

    public void ApplyToSettings(AppSettings s)
    {
        s.TriggerVirtualKeys = TriggerVirtualKeys is { Count: > 0 }
            ? [.. TriggerVirtualKeys]
            : [TriggerKeyHelper.VK_SHIFT];
        s.MinDragDistance = MinDragDistance;
        s.RequireVisibleCursor = RequireVisibleCursor;

        s.OcrLanguage = OcrLanguage;
        s.TargetLanguage = TargetLanguage;
        s.TranslationProvider = TranslationProvider;
        s.FallbackProvider = FallbackProvider;
        s.LocalLlmSystemPrompt = LocalLlmSystemPrompt;
        s.LocalLlmTemperature = LocalLlmTemperature;

        s.WidgetStyleId = StylePresetId;
        s.SelectionStyleId = StylePresetId;
        s.CustomTheme = CustomTheme is null ? null : CustomTheme with { };
        s.CustomSelectionStyle = CustomSelectionStyle is null ? null : CustomSelectionStyle with { };
        s.UseSmartColors = UseSmartColors;
        s.PreserveHighlightColors = PreserveHighlightColors;
        s.PopupMaxWidth = PopupMaxWidth;
        s.PopupFontFamily = PopupFontFamily;
        s.PopupFontSize = PopupFontSize;
        s.PopupLineHeight = PopupLineHeight;
        s.PopupTextAlignment = PopupTextAlignment;
        s.PopupFontWeight = PopupFontWeight;
        s.ShowOriginalText = ShowOriginalText;
        s.ShowWidgetShadow = ShowWidgetShadow;
        s.PopupPosition = PopupPosition;
        s.CoverSelectedArea = CoverSelectedArea;

        s.DismissMode = DismissMode;
        s.PopupDurationSeconds = PopupDurationSeconds;
        s.AutoHideOnMouseMove = DismissMode is PopupDismissMode.MouseMovesAway or PopupDismissMode.TimerOrMouseAway;
        s.AutoHideMouseDistance = AutoHideMouseDistance;
        s.AutoCopyTranslation = AutoCopyTranslation;
        s.ClickPopupToSpeak = ClickPopupToSpeak;
    }

    public AppProfile Clone(string newId, string newName)
    {
        return new AppProfile
        {
            Id = newId,
            Name = newName,
            Description = Description,
            IsBuiltIn = false,
            LinkedApps = [.. LinkedApps],
            TriggerVirtualKeys = [.. TriggerVirtualKeys],
            MinDragDistance = MinDragDistance,
            RequireVisibleCursor = RequireVisibleCursor,
            OcrLanguage = OcrLanguage,
            TargetLanguage = TargetLanguage,
            TranslationProvider = TranslationProvider,
            FallbackProvider = FallbackProvider,
            LocalLlmSystemPrompt = LocalLlmSystemPrompt,
            LocalLlmTemperature = LocalLlmTemperature,
            StylePresetId = StylePresetId,
            CustomTheme = CustomTheme is null ? null : CustomTheme with { },
            CustomSelectionStyle = CustomSelectionStyle is null ? null : CustomSelectionStyle with { },
            UseSmartColors = UseSmartColors,
            PreserveHighlightColors = PreserveHighlightColors,
            PopupMaxWidth = PopupMaxWidth,
            PopupFontFamily = PopupFontFamily,
            PopupFontSize = PopupFontSize,
            PopupLineHeight = PopupLineHeight,
            PopupTextAlignment = PopupTextAlignment,
            PopupFontWeight = PopupFontWeight,
            ShowOriginalText = ShowOriginalText,
            ShowWidgetShadow = ShowWidgetShadow,
            PopupPosition = PopupPosition,
            CoverSelectedArea = CoverSelectedArea,
            DismissMode = DismissMode,
            PopupDurationSeconds = PopupDurationSeconds,
            AutoHideMouseDistance = AutoHideMouseDistance,
            AutoCopyTranslation = AutoCopyTranslation,
            ClickPopupToSpeak = ClickPopupToSpeak
        };
    }
}

public static class ProfileRegistry
{
    public const string DefaultProfileId = "default";
    public const string PetitPlanetProfileId = "petit-planet";
    public const string WebBrowsersProfileId = "web-browsers";
    public const string ReadingPdfProfileId = "reading-pdf";

    public static AppProfile CreateDefaultProfile()
    {
        return new AppProfile
        {
            Id = DefaultProfileId,
            Name = "Default",
            Description = "Standard overlay with Close & Refresh buttons. Auto-hides after timer or press Esc.",
            IsBuiltIn = true,
            LinkedApps = []
        };
    }

    public static AppProfile CreatePetitPlanetProfile()
    {
        return new AppProfile
        {
            Id = PetitPlanetProfileId,
            Name = "Petit Planet",
            Description = "Tailored for Petit Planet dialogue boxes (hidden action buttons, Smart Colors + Highlight Colors, Cover Selected Area). Move the mouse away, wait 6s, or press Esc to dismiss.",
            IsBuiltIn = true,
            LinkedApps = ["PetitPlanet.exe"],
            TriggerVirtualKeys = [TriggerKeyHelper.VK_SHIFT],
            MinDragDistance = 15,
            RequireVisibleCursor = true,
            OcrLanguage = "en-US",
            TargetLanguage = "ar",
            TranslationProvider = TranslationProviderOption.Bing,
            FallbackProvider = FallbackProviderOption.Microsoft,
            StylePresetId = "petit-planet",
            CustomTheme = null,
            CustomSelectionStyle = null,
            UseSmartColors = true,
            PreserveHighlightColors = true,
            PopupMaxWidth = 420,
            PopupFontFamily = "Rubik",
            PopupFontSize = 21,
            PopupLineHeight = 2.15,
            PopupTextAlignment = PopupTextAlignmentOption.Smart,
            PopupFontWeight = "Medium",
            ShowOriginalText = false,
            ShowWidgetShadow = false,
            PopupPosition = PopupPositionOption.CenterOverSelection,
            CoverSelectedArea = true,
            DismissMode = PopupDismissMode.TimerOrMouseAway,
            PopupDurationSeconds = 6,
            AutoHideMouseDistance = 250,
            AutoCopyTranslation = false
        };
    }

    public static AppProfile CreateWebBrowsersProfile()
    {
        return new AppProfile
        {
            Id = WebBrowsersProfileId,
            Name = "Web Browsers",
            Description = "Designed for browsing web pages (positioned below selected text so the original page stays readable, with Close & Refresh buttons). Auto-hides after 8s or press Esc.",
            IsBuiltIn = true,
            LinkedApps = ["chrome.exe", "brave.exe", "msedge.exe", "firefox.exe", "opera.exe", "vivaldi.exe"],
            StylePresetId = "midnight",
            UseSmartColors = false,
            PreserveHighlightColors = false,
            PopupMaxWidth = 440,
            PopupFontFamily = "Segoe UI",
            PopupFontSize = 16,
            PopupLineHeight = 1.4,
            PopupTextAlignment = PopupTextAlignmentOption.Auto,
            PopupFontWeight = "Medium",
            ShowOriginalText = true,
            ShowWidgetShadow = true,
            PopupPosition = PopupPositionOption.BelowSelection,
            CoverSelectedArea = false,
            DismissMode = PopupDismissMode.AfterTimer,
            PopupDurationSeconds = 8,
            AutoCopyTranslation = false
        };
    }

    public static AppProfile CreateReadingPdfProfile()
    {
        return new AppProfile
        {
            Id = ReadingPdfProfileId,
            Name = "Reading & PDF",
            Description = "Designed for reading long paragraphs in PDFs and documents (wider card below selection, manual dismiss so it never disappears while reading). Click \u2715 or press Esc to close.",
            IsBuiltIn = true,
            LinkedApps = ["Acrobat.exe", "SumatraPDF.exe", "WINWORD.EXE", "Obsidian.exe"],
            StylePresetId = "frosted-light",
            UseSmartColors = false,
            PreserveHighlightColors = false,
            PopupMaxWidth = 520,
            PopupFontFamily = "Segoe UI",
            PopupFontSize = 17,
            PopupLineHeight = 1.5,
            PopupTextAlignment = PopupTextAlignmentOption.Justify,
            PopupFontWeight = "Normal",
            ShowOriginalText = true,
            ShowWidgetShadow = true,
            PopupPosition = PopupPositionOption.BelowSelection,
            CoverSelectedArea = false,
            DismissMode = PopupDismissMode.ManualOnly,
            PopupDurationSeconds = 6,
            AutoCopyTranslation = false
        };
    }

    public static AppProfile? TryCreateBuiltIn(string? id)
    {
        if (string.Equals(id, DefaultProfileId, StringComparison.OrdinalIgnoreCase))
            return CreateDefaultProfile();
        if (string.Equals(id, PetitPlanetProfileId, StringComparison.OrdinalIgnoreCase))
            return CreatePetitPlanetProfile();
        if (string.Equals(id, WebBrowsersProfileId, StringComparison.OrdinalIgnoreCase))
            return CreateWebBrowsersProfile();
        if (string.Equals(id, ReadingPdfProfileId, StringComparison.OrdinalIgnoreCase))
            return CreateReadingPdfProfile();
        return null;
    }
}
