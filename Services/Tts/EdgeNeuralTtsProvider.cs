using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Security;
using System.Security.Cryptography;
using System.Text;

namespace Kashaf.Services.Tts;

public sealed class EdgeNeuralTtsProvider : ITtsProvider
{
    private const string TrustedClientToken = "6A5AA1D4EAFF4E9FB37E23D68491D6F4";
    private const string ChromiumFullVersion = "130.0.2849.68";
    private const string ChromiumMajorVersion = "130";
    private const long WinEpochTicks = 11644473600L;

    public static IReadOnlyList<TtsVoiceChoice> CuratedVoices { get; } =
    [
        new("en-US-AriaNeural", "English US — Aria (Female)"),
        new("en-US-GuyNeural", "English US — Guy (Male)"),
        new("en-GB-SoniaNeural", "English UK — Sonia (Female)"),
        new("ar-EG-SalmaNeural", "Arabic Egypt — Salma (Female)"),
        new("ar-EG-ShakirNeural", "Arabic Egypt — Shakir (Male)"),
        new("ar-SA-ZariyahNeural", "Arabic SA — Zariyah (Female)"),
        new("ar-SA-HamedNeural", "Arabic SA — Hamed (Male)"),
        new("ja-JP-NanamiNeural", "Japanese — Nanami"),
        new("fr-FR-DeniseNeural", "French — Denise"),
        new("de-DE-KatjaNeural", "German — Katja"),
        new("es-ES-ElviraNeural", "Spanish — Elvira"),
        new("tr-TR-EmelNeural", "Turkish — Emel"),
        new("it-IT-ElsaNeural", "Italian — Elsa"),
        new("ru-RU-SvetlanaNeural", "Russian — Svetlana"),
        new("zh-CN-XiaoxiaoNeural", "Chinese — Xiaoxiao")
    ];

    public async Task<TtsAudioData?> SynthesizeAsync(
        string text,
        string languageTag,
        string? preferredVoice,
        double speed,
        CancellationToken ct)
    {
        var voiceName = ResolveVoiceName(languageTag, preferredVoice);
        var connectionId = Guid.NewGuid().ToString("N");
        var secMsGec = GenerateSecMsGec();
        var uri = new Uri(
            $"wss://speech.platform.bing.com/consumer/speech/synthesize/readaloud/edge/v1" +
            $"?TrustedClientToken={TrustedClientToken}&Sec-MS-GEC={secMsGec}&Sec-MS-GEC-Version=1-{ChromiumFullVersion}&ConnectionId={connectionId}");

        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("Origin", "chrome-extension://jdiccldimpdaibmpdkjnbmckianbfold");
        ws.Options.SetRequestHeader(
            "User-Agent",
            $"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/{ChromiumMajorVersion}.0.0.0 Safari/537.36 Edg/{ChromiumMajorVersion}.0.0.0");

        await ws.ConnectAsync(uri, ct);

        var timestamp = DateTime.UtcNow.ToString("ddd MMM dd yyyy HH:mm:ss 'GMT+0000 (Coordinated Universal Time)'", CultureInfo.InvariantCulture);
        var configMsg =
            $"X-Timestamp:{timestamp}\r\n" +
            "Content-Type:application/json; charset=utf-8\r\n" +
            "Path:speech.config\r\n\r\n" +
            "{\"context\":{\"synthesis\":{\"audio\":{\"metadataoptions\":{\"sentenceBoundaryEnabled\":\"false\",\"wordBoundaryEnabled\":\"false\"},\"outputFormat\":\"audio-24khz-48kbitrate-mono-mp3\"}}}}";

        await SendTextAsync(ws, configMsg, ct);

        var ratePct = (int)Math.Round((Math.Clamp(speed, 0.5, 2.0) - 1.0) * 100.0);
        var rateStr = ratePct >= 0 ? $"+{ratePct}%" : $"{ratePct}%";
        var escaped = SecurityElement.Escape(text) ?? string.Empty;
        var voiceLang = ExtractVoiceLocale(voiceName);

        var ssml =
            $"<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='{voiceLang}'>" +
            $"<voice name='{voiceName}'><prosody rate='{rateStr}'>{escaped}</prosody></voice></speak>";

        var requestId = Guid.NewGuid().ToString("N");
        var ssmlMsg =
            $"X-RequestId:{requestId}\r\n" +
            "Content-Type:application/ssml+xml\r\n" +
            $"X-Timestamp:{timestamp}Z\r\n" +
            "Path:ssml\r\n\r\n" +
            ssml;

        await SendTextAsync(ws, ssmlMsg, ct);

        using var audioMs = new MemoryStream();
        var buffer = new byte[16384];
        using var frameMs = new MemoryStream();

        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            frameMs.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(buffer, ct);
                if (result.MessageType == WebSocketMessageType.Close)
                    break;
                frameMs.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Close)
                break;

            if (result.MessageType == WebSocketMessageType.Text)
            {
                var msg = Encoding.UTF8.GetString(frameMs.GetBuffer(), 0, (int)frameMs.Length);
                if (msg.Contains("Path:turn.end", StringComparison.OrdinalIgnoreCase))
                    break;
            }
            else if (result.MessageType == WebSocketMessageType.Binary)
            {
                var raw = frameMs.GetBuffer();
                var len = (int)frameMs.Length;
                if (len >= 2)
                {
                    var headerLen = (raw[0] << 8) | raw[1];
                    var payloadOffset = 2 + headerLen;
                    if (payloadOffset < len)
                    {
                        var header = Encoding.ASCII.GetString(raw, 2, headerLen);
                        if (header.Contains("Path:audio", StringComparison.OrdinalIgnoreCase))
                            audioMs.Write(raw, payloadOffset, len - payloadOffset);
                    }
                }
            }
        }

        if (ws.State == WebSocketState.Open)
        {
            try
            {
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);
            }
            catch
            {
            }
        }

        var bytes = audioMs.ToArray();
        return bytes.Length > 0 ? new TtsAudioData(bytes, ".mp3", SpeedAppliedByProvider: true) : null;
    }

    private static Task SendTextAsync(ClientWebSocket ws, string message, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(message);
        return ws.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, ct);
    }

    private static string ResolveVoiceName(string? languageTag, string? preferredVoice)
    {
        if (!string.IsNullOrWhiteSpace(preferredVoice))
            return preferredVoice.Trim();

        var tag = string.IsNullOrWhiteSpace(languageTag) ? "en-US" : languageTag.Trim();
        var exact = CuratedVoices.FirstOrDefault(v => v.VoiceId.StartsWith(tag + "-", StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
            return exact.VoiceId;

        var dash = tag.IndexOf('-');
        var baseLang = dash > 0 ? tag[..dash] : tag;
        var prefix = CuratedVoices.FirstOrDefault(v => v.VoiceId.StartsWith(baseLang + "-", StringComparison.OrdinalIgnoreCase));
        return prefix?.VoiceId ?? "en-US-AriaNeural";
    }

    private static string ExtractVoiceLocale(string voiceName)
    {
        var parts = voiceName.Split('-');
        return parts.Length >= 2 ? $"{parts[0]}-{parts[1]}" : "en-US";
    }

    private static string GenerateSecMsGec()
    {
        var ticks = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + WinEpochTicks;
        ticks -= ticks % 300;
        var winFileTime = ticks * 10_000_000L;
        var raw = $"{winFileTime}{TrustedClientToken}";
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(raw));
        return Convert.ToHexString(hash);
    }
}
