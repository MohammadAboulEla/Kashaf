using System.Net;
using System.Net.Http;
using Kashaf.Models;
using Kashaf.Services.Translators;

namespace Kashaf.Services;

public sealed class TranslationService : IDisposable
{
    private const int MaxCacheEntries = 64;

    private readonly record struct CacheKey(string ProviderId, string Text, string TargetLang, string SourceLang);

    private readonly HttpClient _webHttpClient;
    private readonly HttpClient _llmHttpClient;
    private readonly GoogleTranslationProvider _googleProvider;
    private readonly MicrosoftTranslationProvider _microsoftProvider;
    private readonly BingTranslationProvider _bingProvider;

    private readonly Lock _configLock = new();
    private ITranslationProvider _primaryProvider;
    private ITranslationProvider? _fallbackProvider;

    private readonly Lock _cacheLock = new();
    private readonly Dictionary<CacheKey, LinkedListNode<(CacheKey Key, string Translated)>> _cacheMap = [];
    private readonly LinkedList<(CacheKey Key, string Translated)> _cacheLru = [];

    public TranslationService()
    {
        var webHandler = new SocketsHttpHandler
        {
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10),
            ConnectTimeout = TimeSpan.FromSeconds(3),
            AutomaticDecompression = DecompressionMethods.All
        };

        _webHttpClient = new HttpClient(webHandler)
        {
            Timeout = TimeSpan.FromSeconds(8)
        };
        _webHttpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");

        _llmHttpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(45)
        };

        _googleProvider = new GoogleTranslationProvider(_webHttpClient);
        _microsoftProvider = new MicrosoftTranslationProvider(_webHttpClient);
        _bingProvider = new BingTranslationProvider();
        _primaryProvider = _bingProvider;
        _fallbackProvider = _googleProvider;
    }

    public void Configure(AppSettings settings)
    {
        var primary = BuildProvider(settings.TranslationProvider, settings);
        ITranslationProvider? fallback = null;

        if (settings.FallbackProvider != FallbackProviderOption.None)
        {
            var fbOption = MapFallbackOption(settings.FallbackProvider);
            if (fbOption != settings.TranslationProvider)
                fallback = BuildProvider(fbOption, settings);
        }

        lock (_configLock)
        {
            _primaryProvider = primary;
            _fallbackProvider = fallback;
        }
    }

    public void WarmUp()
    {
        ITranslationProvider primary;
        lock (_configLock)
            primary = _primaryProvider;

        if (ReferenceEquals(primary, _bingProvider))
            _ = _bingProvider.WarmUpAsync();
    }

    public async Task<(string TranslatedText, string? DetectedSourceLang)> TranslateAsync(
        string text,
        string targetLang = "ar",
        string sourceLang = "auto",
        CancellationToken ct = default,
        bool bypassCache = false)
    {
        ITranslationProvider primary;
        ITranslationProvider? fallback;
        lock (_configLock)
        {
            primary = _primaryProvider;
            fallback = _fallbackProvider;
        }

        var primaryKey = new CacheKey(primary.Id, text, targetLang, sourceLang);
        if (!bypassCache && TryGetFromCache(primaryKey, out var cached))
            return (cached, null);

        try
        {
            var translated = await primary.TranslateAsync(text, targetLang, sourceLang, ct);
            if (string.IsNullOrWhiteSpace(translated))
                throw new InvalidOperationException($"{primary.Id} returned empty translation.");

            AddToCache(primaryKey, translated);
            return (translated, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception primaryEx)
        {
            AppLogger.LogError($"TranslationService.Primary({primary.Id})", primaryEx);

            if (fallback is null || ct.IsCancellationRequested)
                throw;

            var fbKey = new CacheKey(fallback.Id, text, targetLang, sourceLang);
            if (!bypassCache && TryGetFromCache(fbKey, out var fbCached))
                return (fbCached, null);

            try
            {
                var fbTranslated = await fallback.TranslateAsync(text, targetLang, sourceLang, ct);
                if (string.IsNullOrWhiteSpace(fbTranslated))
                    throw new InvalidOperationException($"{fallback.Id} returned empty translation.");

                AddToCache(fbKey, fbTranslated);
                AppLogger.LogInfo($"Primary '{primary.Id}' failed; succeeded with fallback '{fallback.Id}'.");
                return (fbTranslated, null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception fbEx)
            {
                AppLogger.LogError($"TranslationService.Fallback({fallback.Id})", fbEx);
                throw new InvalidOperationException(
                    $"{primaryEx.Message} (fallback {fallback.Id} failed: {fbEx.Message})",
                    primaryEx);
            }
        }
    }

    private ITranslationProvider BuildProvider(TranslationProviderOption option, AppSettings settings) => option switch
    {
        TranslationProviderOption.Bing => _bingProvider,
        TranslationProviderOption.Microsoft => _microsoftProvider,
        TranslationProviderOption.Google => _googleProvider,
        TranslationProviderOption.LocalLlm => new LocalLlmTranslationProvider(
            _llmHttpClient,
            settings.LocalLlmBaseUrl,
            settings.LocalLlmModel,
            settings.LocalLlmSystemPrompt,
            settings.LocalLlmTemperature),
        _ => _bingProvider
    };

    private static TranslationProviderOption MapFallbackOption(FallbackProviderOption fallback) => fallback switch
    {
        FallbackProviderOption.Bing => TranslationProviderOption.Bing,
        FallbackProviderOption.Microsoft => TranslationProviderOption.Microsoft,
        FallbackProviderOption.Google => TranslationProviderOption.Google,
        FallbackProviderOption.LocalLlm => TranslationProviderOption.LocalLlm,
        _ => TranslationProviderOption.Google
    };

    private bool TryGetFromCache(CacheKey key, out string translated)
    {
        lock (_cacheLock)
        {
            if (_cacheMap.TryGetValue(key, out var node))
            {
                _cacheLru.Remove(node);
                _cacheLru.AddFirst(node);
                translated = node.Value.Translated;
                return true;
            }
        }

        translated = string.Empty;
        return false;
    }

    private void AddToCache(CacheKey key, string translated)
    {
        lock (_cacheLock)
        {
            if (_cacheMap.TryGetValue(key, out var existing))
            {
                _cacheLru.Remove(existing);
                existing.Value = (key, translated);
                _cacheLru.AddFirst(existing);
                return;
            }

            if (_cacheMap.Count >= MaxCacheEntries && _cacheLru.Last is { } oldest)
            {
                _cacheMap.Remove(oldest.Value.Key);
                _cacheLru.RemoveLast();
            }

            var node = new LinkedListNode<(CacheKey, string)>((key, translated));
            _cacheLru.AddFirst(node);
            _cacheMap[key] = node;
        }
    }

    public void Dispose()
    {
        _webHttpClient.Dispose();
        _llmHttpClient.Dispose();
        _bingProvider.Dispose();
    }
}
