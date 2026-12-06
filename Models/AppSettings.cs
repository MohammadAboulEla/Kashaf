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

public sealed class AppSettings
{
    public bool IsEnabled { get; set; } = true;
    public TriggerKeyOption TriggerKey { get; set; } = TriggerKeyOption.AnyShift;
    public string OcrLanguage { get; set; } = "en-US";
    public string TargetLanguage { get; set; } = "ar";
    public int MinDragDistance { get; set; } = 15;
    public int PopupDurationSeconds { get; set; } = 6;
    public bool AutoCopyTranslation { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
}
