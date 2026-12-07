using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kashaf.Models;
using Kashaf.Services;
using Kashaf.Views;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;
using WpfApp = System.Windows.Application;
using WpfClipboard = System.Windows.Clipboard;

namespace Kashaf;

public partial class App : WpfApp
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private const string SingleInstanceMutexName = "Kashaf_SingleInstance_Mutex";
    private const string ShowSettingsEventName = "Kashaf_ShowSettings_Event";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showSettingsEvent;
    private CancellationTokenSource? _ipcCts;
    private readonly SettingsService _settingsService = new();
    private readonly OcrService _ocrService = new();
    private readonly TranslationService _translationService = new();
    private readonly LlamaServerService _llamaServerService = new();

    private AppSettings _settings = new();
    private UpdateInfo? _availableUpdate;
    private GlobalHookService? _hookService;
    private SelectionOverlayWindow? _overlayWindow;
    private TranslationPopupWindow? _popupWindow;
    private SettingsWindow? _settingsWindow;

    private Forms.NotifyIcon? _trayIcon;
    private Forms.ToolStripMenuItem? _enableMenuItem;
    private Drawing.Icon? _appIcon;
    private ImageSource? _wpfAppIcon;
    private CancellationTokenSource? _captureCts;
    private Drawing.Point _lastStartPoint;
    private Drawing.Point _lastEndPoint;
    private bool _hasLastCapture;
    private string _lastOcrText = string.Empty;
    private bool? _lastOcrIsCentered;
    private string? _lastTaggedOcrText;
    private IReadOnlyList<string>? _lastHighlightPalette;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) => AppLogger.LogError("App.UnhandledException", args.Exception);

        _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            try
            {
                using var existingEvent = EventWaitHandle.OpenExisting(ShowSettingsEventName);
                existingEvent.Set();
            }
            catch
            {
            }
            Shutdown();
            return;
        }

        _showSettingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName);
        _ipcCts = new CancellationTokenSource();
        StartIpcListener(_showSettingsEvent, _ipcCts.Token);

        _settings = _settingsService.Load();
        _settings.StartWithWindows = StartupService.IsEnabled() || _settings.StartWithWindows;

        _overlayWindow = new SelectionOverlayWindow
        {
            ValidateCapture = ValidateActiveCapture
        };
        _popupWindow = new TranslationPopupWindow();
        _popupWindow.RefreshRequested += OnRefreshRequested;

        InitializeTrayIcon();

        _hookService = new GlobalHookService(Dispatcher)
        {
            CanStartCapture = CanInitiateOrCompleteCapture,
            CanCompleteCapture = CanInitiateOrCompleteCapture
        };
        ApplySettingsToRuntime(_settings);
        _hookService.CaptureStarted += OnCaptureStarted;
        _hookService.CaptureCancelled += OnCaptureCancelled;
        _hookService.CaptureCompleted += OnCaptureCompleted;
        _hookService.EscapePressed += OnGlobalEscapePressed;
        _hookService.Start();

        // Warm up the OCR engine and active translator off the UI thread to reduce first-capture latency.
        var initialOcrLang = _settings.OcrLanguage;
        _ = Task.Run(() => _ocrService.WarmUp(initialOcrLang));
        _translationService.WarmUp();

        if (_settings.LlamaAutoStart &&
            !string.IsNullOrWhiteSpace(_settings.LlamaServerExePath) &&
            !string.IsNullOrWhiteSpace(_settings.LlamaModelPath))
        {
            _ = _llamaServerService.StartAsync(_settings);
        }

        var launchedForTray = e.Args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
        if (!launchedForTray && !_settings.StartMinimizedToTray)
            OpenSettings();

        _ = CheckForUpdateOnStartupAsync();
    }

    private async Task CheckForUpdateOnStartupAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4));
            var info = await UpdateService.CheckForUpdateAsync();
            if (!info.IsUpdateAvailable)
                return;

            _availableUpdate = info;
            await Dispatcher.InvokeAsync(() =>
            {
                _settingsWindow?.SetAvailableUpdate(info);
                if (_settings.NotifyOnUpdate)
                {
                    _trayIcon?.ShowBalloonTip(
                        4000,
                        "Kashaf Update Available",
                        $"Version {info.TagName} is available. Open Settings -> Info to update.",
                        Forms.ToolTipIcon.Info);
                }
            });
        }
        catch (Exception ex)
        {
            AppLogger.LogError("App.CheckForUpdateOnStartupAsync", ex);
        }
    }

    private void StartIpcListener(EventWaitHandle showEvent, CancellationToken ct)
    {
        _ = Task.Run(() =>
        {
            WaitHandle[] handles = [showEvent, ct.WaitHandle];
            while (!ct.IsCancellationRequested)
            {
                var signaled = WaitHandle.WaitAny(handles);
                if (signaled == 0)
                    Dispatcher.BeginInvoke(OpenSettings);
                else
                    break;
            }
        }, ct);
    }

    private void InitializeTrayIcon()
    {
        _appIcon = LoadTrayIcon();
        _wpfAppIcon = LoadWpfWindowIcon() ?? Imaging.CreateBitmapSourceFromHIcon(
            _appIcon.Handle,
            Int32Rect.Empty,
            BitmapSizeOptions.FromEmptyOptions());
        if (_wpfAppIcon.CanFreeze)
            _wpfAppIcon.Freeze();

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
            Text = "Kashaf — Shift + Drag to Translate",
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
                ExitApplication,
                win =>
                {
                    win.CaptureBoundsInto(_settings);
                    _settingsService.Save(_settings);
                },
                () => _availableUpdate,
                _llamaServerService);
            if (_wpfAppIcon is not null)
                _settingsWindow.Icon = _wpfAppIcon;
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
        _translationService.Configure(settings);

        if (_hookService is not null)
        {
            _hookService.IsEnabled = settings.IsEnabled;
            _hookService.SetTriggerKeys(settings.TriggerVirtualKeys);
        }

        if (_enableMenuItem is not null && _enableMenuItem.Checked != settings.IsEnabled)
            _enableMenuItem.Checked = settings.IsEnabled;

        if (_trayIcon is not null)
        {
            var label = $"Kashaf — Hold {TriggerKeyHelper.Format(settings.TriggerVirtualKeys)}";
            _trayIcon.Text = label.Length <= 63 ? label : label[..63];
        }

        var theme = ResolveWidgetTheme(settings);
        var selectionStyle = ResolveSelectionStyle(settings);
        var excludeFromCapture = !settings.ShowInScreenCapture;
        _overlayWindow?.SetExcludeFromCapture(excludeFromCapture);
        _popupWindow?.SetExcludeFromCapture(excludeFromCapture);
        _overlayWindow?.ApplyStyle(selectionStyle);
        _popupWindow?.SetMaxWidth(settings.PopupMaxWidth);
        _popupWindow?.SetCoverSelectedArea(settings.CoverSelectedArea);
        _popupWindow?.ConfigureAutoHideOnMouseMove(settings.AutoHideOnMouseMove, settings.AutoHideMouseDistance);
        _popupWindow?.ApplyAppearance(
            theme,
            settings.PopupFontFamily,
            settings.PopupFontSize,
            settings.PopupFontWeight,
            settings.ShowOriginalText,
            settings.ShowWidgetShadow,
            settings.PopupLineHeight,
            settings.PopupTextAlignment);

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
                        var theme = ResolveWidgetTheme(_settings);
                        _popupWindow?.ApplyAppearance(
                            theme,
                            _settings.PopupFontFamily,
                            _settings.PopupFontSize,
                            _settings.PopupFontWeight,
                            _settings.ShowOriginalText,
                            _settings.ShowWidgetShadow,
                            _settings.PopupLineHeight,
                            _settings.PopupTextAlignment);
                    }
                });
            }
        }
        catch (Exception ex)
        {
            AppLogger.LogError("App.EnsureGoogleFontAndReapplyAsync", ex);
        }
    }

    private static WidgetTheme ResolveWidgetTheme(AppSettings settings)
    {
        if (settings.CustomTheme is not null)
            return settings.CustomTheme;

        var saved = settings.SavedWidgetThemes?.FirstOrDefault(
            t => string.Equals(t.Id, settings.WidgetStyleId, StringComparison.OrdinalIgnoreCase));
        return saved ?? WidgetThemeRegistry.GetById(settings.WidgetStyleId);
    }

    private static SelectionStyle ResolveSelectionStyle(AppSettings settings)
    {
        if (settings.CustomSelectionStyle is not null)
            return settings.CustomSelectionStyle;

        var saved = settings.SavedSelectionStyles?.FirstOrDefault(
            s => string.Equals(s.Id, settings.SelectionStyleId, StringComparison.OrdinalIgnoreCase));
        return saved ?? SelectionStyleRegistry.GetById(settings.SelectionStyleId);
    }

    private bool CanInitiateOrCompleteCapture()
    {
        if (!ForegroundAppService.IsForegroundAppAllowed(_settings.AppScopeMode, _settings.ScopedApps))
            return false;

        if (_settings.RequireVisibleCursor && !CursorVisibilityService.IsCursorVisible())
            return false;

        return true;
    }

    private bool ValidateActiveCapture()
    {
        if (_hookService is not null && !_hookService.AreTriggerKeysPhysicallyDown())
        {
            _hookService.CancelActiveCapture(keysReleased: true);
            return false;
        }

        if (!CanInitiateOrCompleteCapture())
        {
            _hookService?.CancelActiveCapture(keysReleased: false);
            return false;
        }

        return true;
    }

    private void OnGlobalEscapePressed()
    {
        if (_popupWindow?.IsVisible == true)
            _popupWindow.Dismiss();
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
        try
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
        catch (Exception ex)
        {
            AppLogger.LogError("App.OnCaptureCompleted", ex);
        }
    }

    private async void OnRefreshRequested()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_lastOcrText))
            {
                _captureCts?.Cancel();
                _captureCts?.Dispose();
                _captureCts = new CancellationTokenSource();
                await TranslateAndShowAsync(_lastOcrText, _lastEndPoint, _captureCts.Token, bypassCache: true);
                return;
            }

            if (!_hasLastCapture)
                return;

            _popupWindow?.Hide();
            await ExecuteCaptureAsync(_lastStartPoint, _lastEndPoint);
        }
        catch (Exception ex)
        {
            AppLogger.LogError("App.OnRefreshRequested", ex);
        }
    }

    private async Task ExecuteCaptureAsync(Drawing.Point startPoint, Drawing.Point endPoint)
    {
        _captureCts?.Cancel();
        _captureCts?.Dispose();
        _captureCts = new CancellationTokenSource();
        var ct = _captureCts.Token;

        try
        {
            _popupWindow?.Hide();

            // Wait for DWM only when either window is not excluded from capture.
            if (_overlayWindow?.IsExcludedFromCapture != true || _popupWindow?.IsExcludedFromCapture != true)
                await Task.Delay(25, ct);

            var rect = ScreenCaptureService.ComputeCaptureRect(startPoint, endPoint);
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            _popupWindow?.SetPlacement(startPoint, endPoint, rect, _settings.PopupPosition);

            var useSmartColors = _settings.UseSmartColors;
            var preserveHighlights = _settings.PreserveHighlightColors;
            var activeTheme = ResolveWidgetTheme(_settings);
            (string BackgroundHex, string TextHex)? smartColors = null;

            Drawing.Bitmap? capturedBitmap = null;
            try
            {
                var softwareBitmap = await Task.Run(() =>
                {
                    var bmp = ScreenCaptureService.CaptureRegion(rect);
                    if (useSmartColors)
                    {
                        var alpha = SmartColorService.ExtractAlpha(activeTheme.Background);
                        smartColors = SmartColorService.ExtractColors(bmp, alpha);
                    }
                    var sw = OcrService.ToSoftwareBitmap(bmp);
                    if (preserveHighlights)
                        capturedBitmap = bmp;
                    else
                        bmp.Dispose();
                    return sw;
                }, ct);

                using var _ = softwareBitmap;

                if (smartColors is { } sc)
                {
                    _popupWindow?.ApplyAppearance(
                        activeTheme with { Background = sc.BackgroundHex, TranslationForeground = sc.TextHex },
                        _settings.PopupFontFamily,
                        _settings.PopupFontSize,
                        _settings.PopupFontWeight,
                        _settings.ShowOriginalText,
                        _settings.ShowWidgetShadow,
                        _settings.PopupLineHeight,
                        _settings.PopupTextAlignment);
                }

                var ocrResult = await _ocrService.RecognizeDetailedAsync(
                    softwareBitmap,
                    _settings.OcrLanguage,
                    capturedBitmap,
                    preserveHighlights);
                var ocrText = ocrResult.Text;

                if (ct.IsCancellationRequested)
                    return;

                if (string.IsNullOrWhiteSpace(ocrText))
                {
                    _lastOcrText = string.Empty;
                    _lastOcrIsCentered = null;
                    _lastTaggedOcrText = null;
                    _lastHighlightPalette = null;
                    return;
                }

                _lastOcrText = ocrText;
                _lastOcrIsCentered = ocrResult.IsCentered;
                _lastTaggedOcrText = ocrResult.TaggedText;
                _lastHighlightPalette = ocrResult.HighlightPalette;
                await TranslateAndShowAsync(ocrText, endPoint, ct);
            }
            finally
            {
                capturedBitmap?.Dispose();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            AppLogger.LogError("App.ExecuteCaptureAsync", ex);
            try
            {
                _popupWindow?.ShowError(endPoint, "Kashaf", $"Translation failed: {ex.Message}", _settings.PopupDurationSeconds);
            }
            catch (Exception uiEx)
            {
                AppLogger.LogError("App.ExecuteCaptureAsync.ShowError", uiEx);
            }
        }
    }

    private async Task TranslateAndShowAsync(string ocrText, Drawing.Point endPoint, CancellationToken ct, bool bypassCache = false)
    {
        try
        {
            _popupWindow?.ShowLoading(endPoint, ocrText, _settings.PopupDurationSeconds);

            var useTaggedInput = _settings.PreserveHighlightColors
                && !string.IsNullOrWhiteSpace(_lastTaggedOcrText)
                && _lastHighlightPalette is { Count: > 0 };

            var inputToTranslate = useTaggedInput ? _lastTaggedOcrText! : ocrText;

            var (translated, _) = await _translationService.TranslateAsync(
                inputToTranslate,
                _settings.TargetLanguage,
                "auto",
                ct,
                bypassCache);

            if (ct.IsCancellationRequested)
                return;

            if (string.IsNullOrWhiteSpace(translated))
            {
                _popupWindow?.ShowError(endPoint, ocrText, "Translation returned empty.", _settings.PopupDurationSeconds);
                return;
            }

            string displayText = translated;
            IReadOnlyList<StyledTextSegment>? segments = null;
            if (useTaggedInput)
            {
                var parsed = HighlightColorService.ParseTranslatedText(translated, _lastHighlightPalette!);
                displayText = parsed.PlainText;
                segments = parsed.Segments;
            }

            _popupWindow?.ShowResult(ocrText, displayText, _settings.TargetLanguage, _settings.PopupDurationSeconds, _lastOcrIsCentered, segments);

            if (_settings.AutoCopyTranslation)
                await TryCopyToClipboardAsync(displayText, ct);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            AppLogger.LogError("App.TranslateAndShowAsync", ex);
            try
            {
                _popupWindow?.ShowError(endPoint, ocrText, $"Translation failed: {ex.Message}", _settings.PopupDurationSeconds);
            }
            catch (Exception uiEx)
            {
                AppLogger.LogError("App.TranslateAndShowAsync.ShowError", uiEx);
            }
        }
    }

    private static async Task TryCopyToClipboardAsync(string text, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                WpfClipboard.SetText(text);
                return;
            }
            catch (COMException ex) when (attempt == 0)
            {
                AppLogger.LogError("App.TryCopyToClipboardAsync.Retry", ex);
                await Task.Delay(30, ct);
            }
            catch (Exception ex)
            {
                AppLogger.LogError("App.TryCopyToClipboardAsync", ex);
                return;
            }
        }
    }

    private static Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var streamInfo = GetResourceStream(new Uri("pack://application:,,,/Assets/appicon.ico"));
            if (streamInfo?.Stream is not null)
            {
                using (streamInfo.Stream)
                    return new Drawing.Icon(streamInfo.Stream);
            }
        }
        catch (Exception ex)
        {
            AppLogger.LogError("App.LoadTrayIcon", ex);
        }
        return CreateBadgeIcon();
    }

    private static ImageSource? LoadWpfWindowIcon()
    {
        try
        {
            var frame = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/appicon.png"));
            if (frame.CanFreeze)
                frame.Freeze();
            return frame;
        }
        catch (Exception ex)
        {
            AppLogger.LogError("App.LoadWpfWindowIcon", ex);
            return null;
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
            _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out _);
        }
    }

    private void ExitApplication()
    {
        try
        {
            _settingsWindow?.CaptureBoundsInto(_settings);
            _settingsService.Save(_settings);
        }
        catch (Exception ex)
        {
            AppLogger.LogError("App.ExitApplication.SaveSettings", ex);
        }

        _ipcCts?.Cancel();
        _ipcCts?.Dispose();
        _showSettingsEvent?.Dispose();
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
        _llamaServerService.Dispose();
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
