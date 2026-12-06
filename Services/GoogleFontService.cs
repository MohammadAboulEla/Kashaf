using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Windows.Media;
using WpfFontFamily = System.Windows.Media.FontFamily;
using WpfFonts = System.Windows.Media.Fonts;

namespace Ocri.Services;

public static partial class GoogleFontService
{
    public static IReadOnlyList<string> CuratedFonts { get; } =
    [
        "Cairo",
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

    private static readonly ConcurrentDictionary<string, WpfFontFamily> LoadedCache =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly string FontsRootDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Ocri",
        "fonts_v2");

    static GoogleFontService()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("Ocri/1.0");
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
        return Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*.ttf").Any();
    }

    public static WpfFontFamily ResolveFontFamily(string? fontName)
    {
        var name = string.IsNullOrWhiteSpace(fontName) ? "Segoe UI" : fontName.Trim();

        if (LoadedCache.TryGetValue(name, out var cached))
            return cached;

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
                        family = new WpfFontFamily(dirUri, $"./#{internalName}");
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

        return new WpfFontFamily(name);
    }

    public static async Task<bool> EnsureDownloadedAsync(string fontName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fontName))
            return false;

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
            catch (HttpRequestException)
            {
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
        Directory.CreateDirectory(dir);

        var downloaded = 0;
        var index = 0;
        foreach (var ttfUrl in urls)
        {
            ct.ThrowIfCancellationRequested();
            var bytes = await Http.GetByteArrayAsync(ttfUrl, ct);
            var targetFile = Path.Combine(dir, $"{SanitizeFileName(fontName)}_{index++}.ttf");
            await File.WriteAllBytesAsync(targetFile, bytes, ct);
            downloaded++;
        }

        LoadedCache.TryRemove(fontName, out _);
        return downloaded > 0;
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
