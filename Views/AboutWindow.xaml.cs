using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using Kashaf.Services;

namespace Kashaf.Views;

public partial class AboutWindow : Window
{
    private readonly Action? _onExitForUpdate;
    private UpdateInfo? _latestInfo;
    private bool _isBusy;

    public AboutWindow(UpdateInfo? cachedUpdate = null, Action? onExitForUpdate = null)
    {
        InitializeComponent();
        _onExitForUpdate = onExitForUpdate;

        var current = UpdateService.GetCurrentVersion();
        VersionTextBlock.Text = $"v{current.Major}.{current.Minor}.{current.Build}";

        if (cachedUpdate is not null)
            ApplyUpdateInfo(cachedUpdate);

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
            AppLogger.LogError("AboutWindow.ApplyBrandFontAsync", ex);
        }
    }

    private void ApplyUpdateInfo(UpdateInfo info)
    {
        _latestInfo = info;
        if (info.IsUpdateAvailable)
        {
            UpdateStatusText.Text = $"Update available: {info.TagName} (current v{info.CurrentVersion.Major}.{info.CurrentVersion.Minor}.{info.CurrentVersion.Build}).";
            InstallUpdateButton.Visibility = !string.IsNullOrWhiteSpace(info.DownloadUrl)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        else
        {
            UpdateStatusText.Text = $"You are up to date (v{info.CurrentVersion.Major}.{info.CurrentVersion.Minor}.{info.CurrentVersion.Build}).";
            InstallUpdateButton.Visibility = Visibility.Collapsed;
        }
    }

    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
            return;

        _isBusy = true;
        CheckUpdateButton.IsEnabled = false;
        InstallUpdateButton.IsEnabled = false;
        UpdateStatusText.Text = "Checking GitHub Releases...";

        try
        {
            var info = await UpdateService.CheckForUpdateAsync();
            ApplyUpdateInfo(info);
        }
        catch (Exception ex)
        {
            UpdateStatusText.Text = $"Update check failed: {ex.Message}";
        }
        finally
        {
            _isBusy = false;
            CheckUpdateButton.IsEnabled = true;
            InstallUpdateButton.IsEnabled = true;
        }
    }

    private async void OnInstallUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _latestInfo is null || !_latestInfo.IsUpdateAvailable)
            return;

        _isBusy = true;
        CheckUpdateButton.IsEnabled = false;
        InstallUpdateButton.IsEnabled = false;
        UpdateProgressBar.Value = 0;
        UpdateProgressBar.Visibility = Visibility.Visible;
        UpdateStatusText.Text = $"Downloading {_latestInfo.TagName}...";

        try
        {
            var progress = new Progress<int>(pct =>
            {
                UpdateProgressBar.Value = pct;
                UpdateStatusText.Text = $"Downloading {_latestInfo.TagName}... {pct}%";
            });

            var extractedDir = await UpdateService.DownloadAndExtractAsync(_latestInfo, progress);
            UpdateStatusText.Text = "Installing update and restarting...";
            UpdateService.LaunchUpdaterAndRestart(extractedDir);

            DialogResult = true;
            Close();
            if (_onExitForUpdate is not null)
                _onExitForUpdate();
            else
                System.Windows.Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            UpdateProgressBar.Visibility = Visibility.Collapsed;
            UpdateStatusText.Text = $"Update failed: {ex.Message}";
            _isBusy = false;
            CheckUpdateButton.IsEnabled = true;
            InstallUpdateButton.IsEnabled = true;
        }
    }

    private void OnRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
        }
    }
}
