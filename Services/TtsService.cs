using System.IO;
using System.Windows;
using System.Windows.Media;
using Kashaf.Models;
using Kashaf.Services.Tts;
using WpfApp = System.Windows.Application;

namespace Kashaf.Services;

public sealed class TtsService : IDisposable
{
    private const int MaxCacheEntries = 16;

    private readonly EdgeNeuralTtsProvider _edgeProvider = new();
    private readonly GoogleTtsProvider _googleProvider = new();
    private readonly WindowsTtsProvider _windowsProvider = new();
    private readonly CustomOpenAiTtsProvider _customProvider = new();

    private readonly Dictionary<string, TtsAudioData> _cache = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _cacheOrder = new();

    private AppSettings _settings = new();
    private CancellationTokenSource? _cts;
    private MediaPlayer? _player;
    private string? _tempFilePath;

    public bool IsSpeaking { get; private set; }

    public event Action<bool>? SpeakingStateChanged;

    public void Configure(AppSettings settings)
    {
        _settings = settings;
        _customProvider.Configure(
            settings.CustomTtsBaseUrl,
            settings.CustomTtsApiKey,
            settings.CustomTtsModel,
            settings.CustomTtsVoice);
    }

    public async Task SpeakAsync(
        string text,
        string languageTag,
        bool isTranslated = false,
        AppSettings? overrideSettings = null)
    {
        Stop();

        if (string.IsNullOrWhiteSpace(text))
            return;

        var active = overrideSettings ?? _settings;
        if (overrideSettings is not null)
        {
            _customProvider.Configure(
                overrideSettings.CustomTtsBaseUrl,
                overrideSettings.CustomTtsApiKey,
                overrideSettings.CustomTtsModel,
                overrideSettings.CustomTtsVoice);
        }

        var cts = new CancellationTokenSource();
        _cts = cts;
        var ct = cts.Token;

        var speed = Math.Clamp(active.TtsSpeed, 0.5, 2.0);
        var volume = Math.Clamp(active.TtsVolume, 0, 100) / 100.0;
        var preferredVoice = isTranslated ? active.TtsTranslatedVoice : active.TtsOriginalVoice;

        try
        {
            var audio = await SynthesizeWithFallbackAsync(text.Trim(), languageTag, active.TtsProvider, preferredVoice, speed, ct);
            if (ct.IsCancellationRequested || audio is null || audio.Bytes.Length == 0)
            {
                CleanupPlayback();
                return;
            }

            var tempPath = Path.Combine(Path.GetTempPath(), $"kashaf_tts_{Guid.NewGuid():N}{audio.FileExtension}");
            await File.WriteAllBytesAsync(tempPath, audio.Bytes, ct);
            if (ct.IsCancellationRequested)
            {
                TryDeleteFile(tempPath);
                return;
            }

            var dispatcher = WpfApp.Current?.Dispatcher;
            if (dispatcher is null)
            {
                TryDeleteFile(tempPath);
                return;
            }

            await dispatcher.InvokeAsync(() =>
            {
                if (ct.IsCancellationRequested || !ReferenceEquals(_cts, cts))
                {
                    TryDeleteFile(tempPath);
                    return;
                }

                _tempFilePath = tempPath;
                var player = new MediaPlayer();
                _player = player;
                player.Volume = volume;
                player.SpeedRatio = audio.SpeedAppliedByProvider ? 1.0 : speed;
                player.MediaEnded += (_, _) =>
                {
                    if (ReferenceEquals(_player, player))
                        CleanupPlayback();
                };
                player.MediaFailed += (_, args) =>
                {
                    AppLogger.LogError("TtsService.MediaFailed", args.ErrorException);
                    if (ReferenceEquals(_player, player))
                        CleanupPlayback();
                };

                player.Open(new Uri(tempPath, UriKind.Absolute));
                player.Play();
                SetSpeaking(true);
            });
        }
        catch (OperationCanceledException)
        {
            CleanupPlayback();
        }
        catch (Exception ex)
        {
            AppLogger.LogError("TtsService.SpeakAsync", ex);
            CleanupPlayback();
        }
    }

    public void Stop()
    {
        var cts = _cts;
        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
        }

        CleanupPlayback();
    }

    private async Task<TtsAudioData?> SynthesizeWithFallbackAsync(
        string text,
        string languageTag,
        TtsProviderOption primary,
        string? preferredVoice,
        double speed,
        CancellationToken ct)
    {
        var chain = BuildProviderChain(primary);
        foreach (var option in chain)
        {
            ct.ThrowIfCancellationRequested();

            var voiceForOption = option == primary ? preferredVoice : null;
            var cacheKey = $"{option}|{languageTag}|{voiceForOption}|{speed:0.##}|{text}";
            if (TryGetCached(cacheKey, out var cached))
                return cached;

            try
            {
                var provider = ResolveProvider(option);
                var audio = await provider.SynthesizeAsync(text, languageTag, voiceForOption, speed, ct);
                if (audio is not null && audio.Bytes.Length > 0)
                {
                    AddToCache(cacheKey, audio);
                    return audio;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppLogger.LogError($"TtsService.Synthesize({option})", ex);
            }
        }

        return null;
    }

    private static IReadOnlyList<TtsProviderOption> BuildProviderChain(TtsProviderOption primary) => primary switch
    {
        TtsProviderOption.EdgeNeural => [TtsProviderOption.EdgeNeural, TtsProviderOption.GoogleTts, TtsProviderOption.WindowsBuiltIn],
        TtsProviderOption.GoogleTts => [TtsProviderOption.GoogleTts, TtsProviderOption.WindowsBuiltIn],
        TtsProviderOption.CustomOpenAi => [TtsProviderOption.CustomOpenAi, TtsProviderOption.WindowsBuiltIn],
        _ => [TtsProviderOption.WindowsBuiltIn]
    };

    private ITtsProvider ResolveProvider(TtsProviderOption option) => option switch
    {
        TtsProviderOption.EdgeNeural => _edgeProvider,
        TtsProviderOption.GoogleTts => _googleProvider,
        TtsProviderOption.CustomOpenAi => _customProvider,
        _ => _windowsProvider
    };

    private bool TryGetCached(string key, out TtsAudioData? audio)
    {
        lock (_cache)
            return _cache.TryGetValue(key, out audio);
    }

    private void AddToCache(string key, TtsAudioData audio)
    {
        lock (_cache)
        {
            if (_cache.ContainsKey(key))
                return;

            if (_cacheOrder.Count >= MaxCacheEntries && _cacheOrder.First is { } oldest)
            {
                _cache.Remove(oldest.Value);
                _cacheOrder.RemoveFirst();
            }

            _cache[key] = audio;
            _cacheOrder.AddLast(key);
        }
    }

    private void CleanupPlayback()
    {
        var player = _player;
        _player = null;
        var tempPath = _tempFilePath;
        _tempFilePath = null;

        var cts = _cts;
        _cts = null;
        cts?.Dispose();

        void StopPlayer()
        {
            if (player is not null)
            {
                try
                {
                    player.Stop();
                    player.Close();
                }
                catch
                {
                }
            }
            if (!string.IsNullOrEmpty(tempPath))
                TryDeleteFile(tempPath);
            SetSpeaking(false);
        }

        var dispatcher = WpfApp.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
            dispatcher.BeginInvoke(StopPlayer);
        else
            StopPlayer();
    }

    private void SetSpeaking(bool value)
    {
        if (IsSpeaking == value)
            return;

        IsSpeaking = value;
        SpeakingStateChanged?.Invoke(value);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        Stop();
        _googleProvider.Dispose();
        _customProvider.Dispose();
    }
}
