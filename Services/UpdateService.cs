using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Kashaf.Services;

public sealed record UpdateInfo(
    Version CurrentVersion,
    Version LatestVersion,
    string TagName,
    string ReleaseUrl,
    string? DownloadUrl,
    string? AssetName,
    string? Sha256Url,
    bool IsUpdateAvailable);

public static class UpdateService
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/MohammadAboulEla/Kashaf/releases/latest";

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Kashaf-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static Version GetCurrentVersion()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v is null ? new Version(1, 0, 0) : new Version(v.Major, v.Minor, Math.Max(0, v.Build));
    }

    public static async Task<UpdateInfo> CheckForUpdateAsync(CancellationToken ct = default)
    {
        using var resp = await Http.GetAsync(LatestReleaseApiUrl, ct);
        resp.EnsureSuccessStatusCode();

        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        var tagName = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? "v1.0.0" : "v1.0.0";
        var htmlUrl = root.TryGetProperty("html_url", out var urlEl)
            ? urlEl.GetString() ?? "https://github.com/MohammadAboulEla/Kashaf/releases"
            : "https://github.com/MohammadAboulEla/Kashaf/releases";

        var latestVersion = ParseVersion(tagName);
        var currentVersion = GetCurrentVersion();

        string? downloadUrl = null;
        string? assetName = null;
        string? sha256Url = null;

        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
                var dl = asset.TryGetProperty("browser_download_url", out var dEl) ? dEl.GetString() : null;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(dl))
                    continue;

                if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && downloadUrl is null)
                {
                    assetName = name;
                    downloadUrl = dl;
                }
                else if (string.Equals(name, "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                {
                    sha256Url = dl;
                }
            }
        }

        return new UpdateInfo(
            currentVersion,
            latestVersion,
            tagName,
            htmlUrl,
            downloadUrl,
            assetName,
            sha256Url,
            latestVersion > currentVersion);
    }

    public static async Task<string> DownloadAndExtractAsync(
        UpdateInfo info,
        IProgress<int>? progress = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(info.DownloadUrl))
            throw new InvalidOperationException("No downloadable release archive found.");

        var workRoot = Path.Combine(
            Path.GetTempPath(),
            $"KashafUpdate_{info.LatestVersion}_{Guid.NewGuid():N}"[..36]);
        Directory.CreateDirectory(workRoot);

        var zipPath = Path.Combine(workRoot, "update.zip");
        var extractDir = Path.Combine(workRoot, "extracted");

        using (var resp = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            var totalBytes = resp.Content.Headers.ContentLength;

            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(zipPath);

            var buffer = new byte[81920];
            long readTotal = 0;
            int read;
            while ((read = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                readTotal += read;
                if (totalBytes > 0)
                    progress?.Report((int)Math.Clamp(readTotal * 100L / totalBytes.Value, 0, 100));
            }
        }

        progress?.Report(100);

        if (!string.IsNullOrWhiteSpace(info.Sha256Url) && !string.IsNullOrWhiteSpace(info.AssetName))
        {
            var sumsText = await Http.GetStringAsync(info.Sha256Url, ct);
            var expectedHash = ParseExpectedSha256(sumsText, info.AssetName);
            if (!string.IsNullOrEmpty(expectedHash))
            {
                await using var fs = File.OpenRead(zipPath);
                var actualBytes = await SHA256.HashDataAsync(fs, ct);
                var actualHash = Convert.ToHexString(actualBytes);
                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 verification failed for the downloaded update.");
            }
        }

        ZipFile.ExtractToDirectory(zipPath, extractDir, overwriteFiles: true);
        return extractDir;
    }

    public static void LaunchUpdaterAndRestart(string extractedDir)
    {
        var workRoot = Directory.GetParent(extractedDir)?.FullName ?? Path.GetTempPath();
        var targetDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var exePath = Path.Combine(targetDir, "Kashaf.exe");
        var pid = Environment.ProcessId;
        var scriptPath = Path.Combine(workRoot, "apply_update.ps1");

        var script = $$"""
$ErrorActionPreference = 'Stop'
$pidToWait = {{pid}}
for ($i = 0; $i -lt 30; $i++) {
    if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
    Start-Sleep -Milliseconds 500
}
Copy-Item -Path "{{extractedDir}}\*" -Destination "{{targetDir}}" -Recurse -Force
Start-Process -FilePath "{{exePath}}" -WorkingDirectory "{{targetDir}}"
Remove-Item -Path "{{workRoot}}" -Recurse -Force -ErrorAction SilentlyContinue
""";

        File.WriteAllText(scriptPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }

    private static Version ParseVersion(string tag)
    {
        var clean = tag.Trim().TrimStart('v', 'V');
        var dash = clean.IndexOf('-');
        if (dash > 0)
            clean = clean[..dash];

        if (Version.TryParse(clean, out var parsed))
            return new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));

        return new Version(1, 0, 0);
    }

    private static string? ParseExpectedSha256(string sumsText, string assetName)
    {
        foreach (var rawLine in sumsText.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = rawLine.Trim().Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && string.Equals(parts[^1].TrimStart('*'), assetName, StringComparison.OrdinalIgnoreCase))
                return parts[0].Trim();
        }
        return null;
    }
}
