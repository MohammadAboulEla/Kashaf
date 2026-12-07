using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using Kashaf.Models;

namespace Kashaf.Services;

public enum LlamaServerState
{
    Stopped,
    Starting,
    Running,
    Error
}

public sealed class LlamaServerService : IDisposable
{
    private readonly Lock _lock = new();
    private readonly HttpClient _healthClient = new() { Timeout = TimeSpan.FromMilliseconds(900) };
    private Process? _process;
    private CancellationTokenSource? _startCts;

    public LlamaServerState State { get; private set; } = LlamaServerState.Stopped;
    public string StatusMessage { get; private set; } = "Stopped";

    public event Action<LlamaServerState, string>? StateChanged;

    public async Task StartAsync(AppSettings settings)
    {
        var exePath = settings.LlamaServerExePath?.Trim() ?? string.Empty;
        var modelPath = settings.LlamaModelPath?.Trim() ?? string.Empty;

        if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
        {
            SetState(LlamaServerState.Error, "llama-server.exe not found");
            return;
        }

        if (string.IsNullOrEmpty(modelPath) || !File.Exists(modelPath))
        {
            SetState(LlamaServerState.Error, "GGUF model file not found");
            return;
        }

        Stop();

        var port = Math.Clamp(settings.LlamaPort, 1, 65535);
        var ngl = Math.Clamp(settings.LlamaGpuLayers, 0, 999);
        var ctx = Math.Clamp(settings.LlamaCtxSize, 256, 131072);

        var args = new StringBuilder();
        args.Append($"-m \"{modelPath}\" --host 127.0.0.1 --port {port} -ngl {ngl} -c {ctx}");
        if (!string.IsNullOrWhiteSpace(settings.LlamaExtraArgs))
            args.Append(' ').Append(settings.LlamaExtraArgs.Trim());

        var cts = new CancellationTokenSource();
        Process proc;
        lock (_lock)
        {
            _startCts = cts;
            proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = args.ToString(),
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true
                },
                EnableRaisingEvents = true
            };
            proc.Exited += (_, _) =>
            {
                lock (_lock)
                {
                    if (_process != proc)
                        return;
                    _process = null;
                }
                SetState(LlamaServerState.Stopped, "Stopped");
            };

            try
            {
                if (!proc.Start())
                {
                    SetState(LlamaServerState.Error, "Failed to start process");
                    return;
                }
                _process = proc;
            }
            catch (Exception ex)
            {
                AppLogger.LogError("LlamaServerService.StartAsync", ex);
                SetState(LlamaServerState.Error, ex.Message);
                return;
            }
        }

        SetState(LlamaServerState.Starting, "Starting...");

        var healthUrl = $"http://127.0.0.1:{port}/health";
        var deadline = DateTime.UtcNow.AddSeconds(45);
        while (DateTime.UtcNow < deadline && !cts.IsCancellationRequested)
        {
            if (proc.HasExited)
            {
                SetState(LlamaServerState.Error, $"Exited ({proc.ExitCode})");
                return;
            }

            try
            {
                using var resp = await _healthClient.GetAsync(healthUrl, cts.Token);
                if (resp.IsSuccessStatusCode)
                {
                    SetState(LlamaServerState.Running, $"Running (:{port})");
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
            }

            try
            {
                await Task.Delay(500, cts.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        if (!cts.IsCancellationRequested && !proc.HasExited)
            SetState(LlamaServerState.Running, $"Running (:{port})");
    }

    public void Stop()
    {
        Process? proc;
        CancellationTokenSource? cts;
        lock (_lock)
        {
            cts = _startCts;
            _startCts = null;
            proc = _process;
            _process = null;
        }

        try { cts?.Cancel(); } catch { }
        try { cts?.Dispose(); } catch { }

        if (proc is not null)
        {
            try
            {
                if (!proc.HasExited)
                    proc.Kill(entireProcessTree: true);
            }
            catch (Exception ex)
            {
                AppLogger.LogError("LlamaServerService.Stop", ex);
            }
            finally
            {
                proc.Dispose();
            }
        }

        SetState(LlamaServerState.Stopped, "Stopped");
    }

    private void SetState(LlamaServerState state, string message)
    {
        State = state;
        StatusMessage = message;
        StateChanged?.Invoke(state, message);
    }

    public void Dispose()
    {
        Stop();
        _healthClient.Dispose();
    }
}
