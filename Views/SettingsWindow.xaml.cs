using System.ComponentModel;
using System.Windows;
using Ocri.Models;

namespace Ocri.Views;

public partial class SettingsWindow : Window
{
    private sealed record LanguageChoice(string Code, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record TriggerChoice(TriggerKeyOption Option, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private static readonly TriggerChoice[] TriggerChoices =
    [
        new(TriggerKeyOption.AnyShift, "Any Shift (Left or Right)"),
        new(TriggerKeyOption.LeftShift, "Left Shift"),
        new(TriggerKeyOption.RightShift, "Right Shift"),
        new(TriggerKeyOption.LeftAlt, "Left Alt"),
        new(TriggerKeyOption.RightAlt, "Right Alt"),
        new(TriggerKeyOption.LeftCtrl, "Left Ctrl")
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

    private bool _allowClose;
    private readonly Action<AppSettings> _onSave;
    private readonly Action _onQuit;

    public SettingsWindow(
        AppSettings currentSettings,
        IReadOnlyList<(string Tag, string DisplayName)> ocrLanguages,
        Action<AppSettings> onSave,
        Action onQuit)
    {
        InitializeComponent();

        _onSave = onSave;
        _onQuit = onQuit;

        TriggerKeyCombo.ItemsSource = TriggerChoices;
        TargetLanguageCombo.ItemsSource = TargetLanguages;

        var ocrChoices = ocrLanguages
            .Select(l => new LanguageChoice(l.Tag, $"{l.DisplayName} ({l.Tag})"))
            .ToList();
        if (ocrChoices.Count == 0)
            ocrChoices.Add(new LanguageChoice("en-US", "English (en-US)"));

        OcrLanguageCombo.ItemsSource = ocrChoices;

        LoadFromSettings(currentSettings);
    }

    public void LoadFromSettings(AppSettings settings)
    {
        EnabledCheckBox.IsChecked = settings.IsEnabled;
        TriggerKeyCombo.SelectedItem = TriggerChoices.FirstOrDefault(x => x.Option == settings.TriggerKey)
            ?? TriggerChoices[0];

        var ocrItems = (IReadOnlyList<LanguageChoice>)OcrLanguageCombo.ItemsSource;
        OcrLanguageCombo.SelectedItem = ocrItems.FirstOrDefault(
            x => string.Equals(x.Code, settings.OcrLanguage, StringComparison.OrdinalIgnoreCase))
            ?? ocrItems[0];

        TargetLanguageCombo.SelectedItem = TargetLanguages.FirstOrDefault(
            x => string.Equals(x.Code, settings.TargetLanguage, StringComparison.OrdinalIgnoreCase))
            ?? TargetLanguages[0];

        MinDragSlider.Value = Math.Clamp(settings.MinDragDistance, 8, 60);
        PopupDurationSlider.Value = Math.Clamp(settings.PopupDurationSeconds, 0, 30);
        AutoCopyCheckBox.IsChecked = settings.AutoCopyTranslation;
        StartWithWindowsCheckBox.IsChecked = settings.StartWithWindows;

        UpdateSliderLabels();
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void OnMinDragChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateSliderLabels();

    private void OnPopupDurationChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateSliderLabels();

    private void UpdateSliderLabels()
    {
        if (MinDragValueText is not null)
            MinDragValueText.Text = $"{(int)MinDragSlider.Value} px";

        if (PopupDurationValueText is not null)
        {
            var sec = (int)PopupDurationSlider.Value;
            PopupDurationValueText.Text = sec == 0 ? "Manual" : $"{sec} s";
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var updated = new AppSettings
        {
            IsEnabled = EnabledCheckBox.IsChecked == true,
            TriggerKey = (TriggerKeyCombo.SelectedItem as TriggerChoice)?.Option ?? TriggerKeyOption.AnyShift,
            OcrLanguage = (OcrLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "en-US",
            TargetLanguage = (TargetLanguageCombo.SelectedItem as LanguageChoice)?.Code ?? "ar",
            MinDragDistance = (int)MinDragSlider.Value,
            PopupDurationSeconds = (int)PopupDurationSlider.Value,
            AutoCopyTranslation = AutoCopyCheckBox.IsChecked == true,
            StartWithWindows = StartWithWindowsCheckBox.IsChecked == true
        };

        _onSave(updated);
        Hide();
    }

    private void OnQuitClick(object sender, RoutedEventArgs e)
    {
        _onQuit();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }
    }
}
