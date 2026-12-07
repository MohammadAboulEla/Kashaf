using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Windows.Media;
using WpfFontFamily = System.Windows.Media.FontFamily;
using WpfFonts = System.Windows.Media.Fonts;

namespace Kashaf.Services;

public static partial class GoogleFontService
{
    public const string SystemDefaultFontName = "System Default";

    public static IReadOnlyList<string> CuratedFonts { get; } =
    [
        "Cairo",
        "Rubik",
        "Tajawal",
        "Noto Sans Arabic",
        "IBM Plex Sans Arabic",
        "Almarai",
        "Readex Pro",
        "Amiri",
        "Inter",
        "Roboto",
        "Poppins"
    ];

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(12)
    };

    private const string CompleteMarker = ".complete";

    private static readonly ConcurrentDictionary<string, WpfFontFamily> LoadedCache =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly ConcurrentDictionary<string, SemaphoreSlim> DownloadLocks =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly Lazy<HashSet<string>> SystemFontNames = new(() =>
        new HashSet<string>(
            WpfFonts.SystemFontFamilies.Select(f => f.Source),
            StringComparer.OrdinalIgnoreCase));

    public static bool IsSystemFontInstalled(string? fontName) =>
        !string.IsNullOrWhiteSpace(fontName) && SystemFontNames.Value.Contains(fontName.Trim());

    private static readonly string FontsRootDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Kashaf",
        "fonts_v2");

    static GoogleFontService()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("Kashaf/1.0");
    }

    public static bool IsGoogleFont(string? fontName)
    {
        if (string.IsNullOrWhiteSpace(fontName))
            return false;

        return CuratedFonts.Any(f => string.Equals(f, fontName, StringComparison.OrdinalIgnoreCase))
            || HasCachedFont(fontName);
    }

    public static bool HasCachedFont(string? fontName)
    {
        if (string.IsNullOrWhiteSpace(fontName))
            return false;

        var dir = GetFontDir(fontName);
        return Directory.Exists(dir)
            && File.Exists(Path.Combine(dir, CompleteMarker))
            && Directory.EnumerateFiles(dir, "*.ttf").Any();
    }

    public static WpfFontFamily ResolveFontFamily(string? fontName)
    {
        var name = string.IsNullOrWhiteSpace(fontName) ? SystemDefaultFontName : fontName.Trim();

        if (string.Equals(name, SystemDefaultFontName, StringComparison.OrdinalIgnoreCase))
            return System.Windows.SystemFonts.MessageFontFamily;

        if (LoadedCache.TryGetValue(name, out var cached))
            return cached;

        if (IsSystemFontInstalled(name))
        {
            var sysFamily = new WpfFontFamily(
                string.Equals(name, "Tahoma", StringComparison.OrdinalIgnoreCase)
                    ? "Tahoma, Segoe UI"
                    : $"{name}, Tahoma, Segoe UI");
            LoadedCache[name] = sysFamily;
            return sysFamily;
        }

        if (HasCachedFont(name))
        {
            var dir = GetFontDir(name);
            var dirUri = new Uri(dir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, UriKind.Absolute);
            var firstTtf = Directory.EnumerateFiles(dir, "*.ttf").FirstOrDefault();

            WpfFontFamily? family = null;
            if (!string.IsNullOrEmpty(firstTtf))
            {
                try
                {
                    var glyph = new GlyphTypeface(new Uri(firstTtf, UriKind.Absolute));
                    var internalName = glyph.FamilyNames.Values.FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(internalName))
                        family = new WpfFontFamily(dirUri, $"./#{internalName}, Tahoma, Segoe UI");
                }
                catch
                {
                }
            }

            family ??= WpfFonts.GetFontFamilies(dirUri).FirstOrDefault();
            if (family is not null)
            {
                LoadedCache[name] = family;
                return family;
            }
        }

        return new WpfFontFamily(
            string.Equals(name, "Tahoma", StringComparison.OrdinalIgnoreCase)
                ? "Tahoma, Segoe UI"
                : $"{name}, Tahoma, Segoe UI");
    }

    public static async Task<bool> EnsureDownloadedAsync(string fontName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fontName))
            return false;

        if (IsSystemFontInstalled(fontName) || HasCachedFont(fontName))
            return true;

        var gate = DownloadLocks.GetOrAdd(fontName, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (HasCachedFont(fontName))
                return true;

            var encoded = Uri.EscapeDataString(fontName);
            string[] candidateUrls =
            [
                $"https://fonts.googleapis.com/css?family={encoded}:300,400,500,600,700,800&subset=arabic,latin",
                $"https://fonts.googleapis.com/css?family={encoded}:400,700&subset=arabic,latin",
                $"https://fonts.googleapis.com/css?family={encoded}&subset=arabic,latin"
            ];

            string? css = null;
            foreach (var url in candidateUrls)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    css = await Http.GetStringAsync(url, ct);
                    if (!string.IsNullOrWhiteSpace(css) && TtfUrlRegex().IsMatch(css))
                        break;
                }
                catch (HttpRequestException ex)
                {
                    AppLogger.LogError($"GoogleFontService.FetchCss({fontName})", ex);
                }
            }

            if (string.IsNullOrWhiteSpace(css))
                return false;

            var urls = TtfUrlRegex()
                .Matches(css)
                .Select(m => m.Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (urls.Count == 0)
                return false;

            var dir = GetFontDir(fontName);
            var stagingDir = $"{dir}.tmp_{Guid.NewGuid():N}";
            Directory.CreateDirectory(stagingDir);

            try
            {
                var safeName = SanitizeFileName(fontName);
                var items = urls.Select((ttfUrl, idx) => (ttfUrl, idx)).ToList();

                await Parallel.ForEachAsync(
                    items,
                    new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct },
                    async (item, token) =>
                    {
                        var bytes = await Http.GetByteArrayAsync(item.ttfUrl, token);
                        var targetFile = Path.Combine(stagingDir, $"{safeName}_{item.idx}.ttf");
                        await File.WriteAllBytesAsync(targetFile, bytes, token);
                    });

                await File.WriteAllTextAsync(Path.Combine(stagingDir, CompleteMarker), string.Empty, ct);

                if (Directory.Exists(dir))
                    Directory.Delete(dir, recursive: true);

                Directory.Move(stagingDir, dir);
                LoadedCache.TryRemove(fontName, out _);
                return true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                AppLogger.LogError($"GoogleFontService.EnsureDownloadedAsync({fontName})", ex);
                throw;
            }
            finally
            {
                if (Directory.Exists(stagingDir))
                {
                    try { Directory.Delete(stagingDir, recursive: true); } catch { }
                }
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private static string GetFontDir(string fontName) =>
        Path.Combine(FontsRootDir, SanitizeFileName(fontName));

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }

    [GeneratedRegex(@"https://fonts\.gstatic\.com/[^\s)'""]+\.ttf", RegexOptions.IgnoreCase)]
    private static partial Regex TtfUrlRegex();
}
