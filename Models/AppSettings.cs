namespace Ocri.Models;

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

public sealed class AppSettings
{
    public bool IsEnabled { get; set; } = true;
    public TriggerKeyOption TriggerKey { get; set; } = TriggerKeyOption.AnyShift;
    public List<int> TriggerVirtualKeys { get; set; } = [TriggerKeyHelper.VK_SHIFT];
    public string OcrLanguage { get; set; } = "en-US";
    public string TargetLanguage { get; set; } = "ar";
    public int MinDragDistance { get; set; } = 15;
    public int PopupDurationSeconds { get; set; } = 6;
    public bool AutoCopyTranslation { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public string WidgetStyleId { get; set; } = "midnight";
    public string PopupFontFamily { get; set; } = "Segoe UI";
    public int PopupFontSize { get; set; } = 17;
    public string PopupFontWeight { get; set; } = "Medium";
    public bool ShowOriginalText { get; set; } = true;
    public bool ShowWidgetShadow { get; set; } = true;
    public PopupPositionOption PopupPosition { get; set; } = PopupPositionOption.CenterOverSelection;
}
