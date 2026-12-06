using System.Runtime.InteropServices;
using System.Windows;
using Ocri.Models;
using Ocri.Services;
using Ocri.Views;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;
using WpfApp = System.Windows.Application;
using WpfClipboard = System.Windows.Clipboard;

namespace Ocri;

public partial class App : WpfApp
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private Mutex? _singleInstanceMutex;
    private readonly SettingsService _settingsService = new();
    private readonly OcrService _ocrService = new();
    private readonly TranslationService _translationService = new();

    private AppSettings _settings = new();
    private GlobalHookService? _hookService;
    private SelectionOverlayWindow? _overlayWindow;
    private TranslationPopupWindow? _popupWindow;
    private SettingsWindow? _settingsWindow;

    private Forms.NotifyIcon? _trayIcon;
    private Forms.ToolStripMenuItem? _enableMenuItem;
    private Drawing.Icon? _appIcon;
    private CancellationTokenSource? _captureCts;
    private Drawing.Point _lastStartPoint;
    private Drawing.Point _lastEndPoint;
    private bool _hasLastCapture;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, "Ocri_SingleInstance_Mutex", out var createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        _settings = _settingsService.Load();
        _settings.StartWithWindows = StartupService.IsEnabled() || _settings.StartWithWindows;

        _overlayWindow = new SelectionOverlayWindow();
        _popupWindow = new TranslationPopupWindow();
        _popupWindow.RefreshRequested += OnRefreshRequested;

        InitializeTrayIcon();

        _hookService = new GlobalHookService(Dispatcher);
        ApplySettingsToRuntime(_settings);
        _hookService.CaptureStarted += OnCaptureStarted;
        _hookService.CaptureCancelled += OnCaptureCancelled;
        _hookService.CaptureCompleted += OnCaptureCompleted;
        _hookService.Start();
    }

    private void InitializeTrayIcon()
    {
        _appIcon = CreateBadgeIcon();

        var menu = new Forms.ContextMenuStrip();
        var settingsItem = new Forms.ToolStripMenuItem("Settings...")
        {
            Font = new Drawing.Font(menu.Font, Drawing.FontStyle.Bold)
        };
        settingsItem.Click += (_, _) => OpenSettings();

        _enableMenuItem = new Forms.ToolStripMenuItem("Enable Capture")
        {
            CheckOnClick = true,
            Checked = _settings.IsEnabled
        };
        _enableMenuItem.CheckedChanged += (_, _) =>
        {
            _settings.IsEnabled = _enableMenuItem.Checked;
            _settingsService.Save(_settings);
            ApplySettingsToRuntime(_settings);
        };

        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => ExitApplication();

        menu.Items.Add(settingsItem);
        menu.Items.Add(_enableMenuItem);
        menu.Items.Add(new Forms.ToolStripSeparator());

        if (ElevationService.IsAdministrator())
        {
            var adminItem = new Forms.ToolStripMenuItem("Running as Administrator")
            {
                Enabled = false
            };
            menu.Items.Add(adminItem);
        }
        else
        {
            var adminItem = new Forms.ToolStripMenuItem("Restart as Administrator (for Games)");
            adminItem.Click += (_, _) => RestartAsAdministrator();
            menu.Items.Add(adminItem);
        }

        menu.Items.Add(exitItem);

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = _appIcon,
            Text = "Ocri — Shift + Drag to Translate",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => OpenSettings();
    }

    private void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            var languages = _ocrService.GetAvailableLanguages();
            _settingsWindow = new SettingsWindow(
                _settings,
                languages,
                SaveSettings,
                isRecording =>
                {
                    if (_hookService is not null)
                        _hookService.IsSuspended = isRecording;
                },
                RestartAsAdministrator,
                ExitApplication);
        }
        else
        {
            _settingsWindow.LoadFromSettings(_settings);
        }

        _settingsWindow.Show();
        if (_settingsWindow.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private void SaveSettings(AppSettings updated)
    {
        _settings = updated;
        _settingsService.Save(_settings);
        StartupService.SetEnabled(_settings.StartWithWindows);
        ApplySettingsToRuntime(_settings);
    }

    private void ApplySettingsToRuntime(AppSettings settings)
    {
        if (_hookService is not null)
        {
            _hookService.IsEnabled = settings.IsEnabled;
            _hookService.SetTriggerKeys(settings.TriggerVirtualKeys);
        }

        if (_enableMenuItem is not null && _enableMenuItem.Checked != settings.IsEnabled)
            _enableMenuItem.Checked = settings.IsEnabled;

        if (_trayIcon is not null)
        {
            var label = $"Ocri — Hold {TriggerKeyHelper.Format(settings.TriggerVirtualKeys)}";
            _trayIcon.Text = label.Length <= 63 ? label : label[..63];
        }

        var theme = WidgetThemeRegistry.GetById(settings.WidgetStyleId);
        _popupWindow?.ApplyAppearance(
            theme,
            settings.PopupFontFamily,
            settings.PopupFontSize,
            settings.PopupFontWeight,
            settings.ShowOriginalText,
            settings.ShowWidgetShadow);

        if (GoogleFontService.IsGoogleFont(settings.PopupFontFamily) &&
            !GoogleFontService.HasCachedFont(settings.PopupFontFamily))
        {
            _ = EnsureGoogleFontAndReapplyAsync(settings);
        }
    }

    private async Task EnsureGoogleFontAndReapplyAsync(AppSettings settings)
    {
        try
        {
            if (await GoogleFontService.EnsureDownloadedAsync(settings.PopupFontFamily))
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    if (string.Equals(_settings.PopupFontFamily, settings.PopupFontFamily, StringComparison.OrdinalIgnoreCase))
                    {
                        var theme = WidgetThemeRegistry.GetById(_settings.WidgetStyleId);
                        _popupWindow?.ApplyAppearance(
                            theme,
                            _settings.PopupFontFamily,
                            _settings.PopupFontSize,
                            _settings.PopupFontWeight,
                            _settings.ShowOriginalText,
                            _settings.ShowWidgetShadow);
                    }
                });
            }
        }
        catch
        {
        }
    }

    private void OnCaptureStarted(Drawing.Point startPoint)
    {
        _overlayWindow?.BeginTracking(startPoint, _settings.MinDragDistance);
    }

    private void OnCaptureCancelled()
    {
        _overlayWindow?.StopTracking();
    }

    private async void OnCaptureCompleted(Drawing.Point startPoint, Drawing.Point endPoint)
    {
        _overlayWindow?.StopTracking();

        var dx = endPoint.X - startPoint.X;
        var dy = endPoint.Y - startPoint.Y;
        var distance = Math.Sqrt((double)dx * dx + (double)dy * dy);
        if (distance < _settings.MinDragDistance)
            return;

        _lastStartPoint = startPoint;
        _lastEndPoint = endPoint;
        _hasLastCapture = true;

        await ExecuteCaptureAsync(startPoint, endPoint);
    }

    private async void OnRefreshRequested()
    {
        if (!_hasLastCapture)
            return;

        _popupWindow?.Hide();
        await ExecuteCaptureAsync(_lastStartPoint, _lastEndPoint);
    }

    private async Task ExecuteCaptureAsync(Drawing.Point startPoint, Drawing.Point endPoint)
    {
        _captureCts?.Cancel();
        _captureCts?.Dispose();
        _captureCts = new CancellationTokenSource();
        var ct = _captureCts.Token;

        try
        {
            // Give DWM a moment to clear the selection/popup overlay before capturing the screen.
            await Task.Delay(25, ct);

            var rect = ScreenCaptureService.ComputeCaptureRect(startPoint, endPoint);
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            _popupWindow?.SetPlacement(startPoint, endPoint, rect, _settings.PopupPosition);

            using var bitmap = ScreenCaptureService.CaptureRegion(rect);
            var ocrText = await _ocrService.RecognizeAsync(bitmap, _settings.OcrLanguage);

            if (ct.IsCancellationRequested)
                return;

            if (string.IsNullOrWhiteSpace(ocrText))
            {
                _popupWindow?.ShowError(endPoint, "Ocri", "No text detected in selected region.", _settings.PopupDurationSeconds);
                return;
            }

            _popupWindow?.ShowLoading(endPoint, ocrText, _settings.PopupDurationSeconds);

            var (translated, _) = await _translationService.TranslateAsync(
                ocrText,
                _settings.TargetLanguage,
                "auto",
                ct);

            if (ct.IsCancellationRequested)
                return;

            if (string.IsNullOrWhiteSpace(translated))
            {
                _popupWindow?.ShowError(endPoint, ocrText, "Translation returned empty.", _settings.PopupDurationSeconds);
                return;
            }

            _popupWindow?.ShowResult(ocrText, translated, _settings.TargetLanguage, _settings.PopupDurationSeconds);

            if (_settings.AutoCopyTranslation)
                WpfClipboard.SetText(translated);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _popupWindow?.ShowError(endPoint, "Ocri", $"Translation failed: {ex.Message}", _settings.PopupDurationSeconds);
        }
    }

    private static Drawing.Icon CreateBadgeIcon()
    {
        using var bmp = new Drawing.Bitmap(32, 32);
        using var g = Drawing.Graphics.FromImage(bmp);
        g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Drawing.Color.Transparent);

        using var bgBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(0, 120, 212));
        g.FillEllipse(bgBrush, 2, 2, 28, 28);

        using var font = new Drawing.Font("Segoe UI", 16, Drawing.FontStyle.Bold, Drawing.GraphicsUnit.Pixel);
        using var textBrush = new Drawing.SolidBrush(Drawing.Color.White);
        using var sf = new Drawing.StringFormat
        {
            Alignment = Drawing.StringAlignment.Center,
            LineAlignment = Drawing.StringAlignment.Center
        };
        g.DrawString("O", font, textBrush, new Drawing.RectangleF(2, 2, 28, 28), sf);

        var hIcon = bmp.GetHicon();
        try
        {
            return (Drawing.Icon)Drawing.Icon.FromHandle(hIcon).Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private void RestartAsAdministrator()
    {
        if (ElevationService.IsAdministrator())
            return;

        if (_singleInstanceMutex is not null)
        {
            try { _singleInstanceMutex.ReleaseMutex(); } catch (ApplicationException) { }
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        if (ElevationService.RestartAsAdministrator())
        {
            ExitApplication();
        }
        else
        {
            _singleInstanceMutex = new Mutex(true, "Ocri_SingleInstance_Mutex", out _);
        }
    }

    private void ExitApplication()
    {
        try
        {
            _settingsService.Save(_settings);
        }
        catch
        {
        }

        _captureCts?.Cancel();
        _captureCts?.Dispose();
        _hookService?.Dispose();

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }

        _appIcon?.Dispose();
        _translationService.Dispose();
        _settingsWindow?.ForceClose();
        _overlayWindow?.Close();
        _popupWindow?.Close();

        if (_singleInstanceMutex is not null)
        {
            try { _singleInstanceMutex.ReleaseMutex(); } catch (ApplicationException) { }
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        Shutdown();
    }
}
