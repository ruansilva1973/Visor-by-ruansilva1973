using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Visor.Service.Services;

namespace Visor.Studio;

internal sealed class EmbeddedServiceHost : IAsyncDisposable
{
    private const string DataDir       = @"C:\ProgramData\VisorByRuansilva1973";
    private const string ConfigPath    = @"C:\ProgramData\VisorByRuansilva1973\config.json";
    private const string LiveFramePath = @"C:\ProgramData\VisorByRuansilva1973\live_frame.jpg";
    private const string LogPath       = @"C:\ProgramData\VisorByRuansilva1973\service.log";
    private const string PortName      = "COM3";
    private const int    BaudRate      = 2_000_000;

    private readonly CancellationTokenSource _cts = new();
    private Task? _loopTask;

    public void Start()
    {
        if (_loopTask is not null) return;
        Directory.CreateDirectory(DataDir);
        _loopTask = Task.Run(() => RunAsync(_cts.Token));
    }

    private static void Log(string msg)
    {
        try
        {
            File.AppendAllText(
                LogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [HOST] {msg}{Environment.NewLine}");
        }
        catch { }
    }

    private static async Task RunAsync(CancellationToken ct)
    {
        Log("Host embutido iniciado (HongtaiWrapped, wrapped=True).");

        using var transport = new SerialDisplayTransport
        {
            HeaderMode = "HongtaiWrapped",
            Wrapped    = true
        };

        long sentCount = 0;
        DateTime lastLog = DateTime.MinValue;
        bool brightnessApplied = false;

        while (!ct.IsCancellationRequested && !transport.IsConnected)
        {
            var ok = await transport.ConnectAsync(PortName, BaudRate);
            if (ok)
            {
                Log($"Conectado em {PortName} @ {BaudRate}.");
                break;
            }
            Log($"Falha ao conectar em {PortName}; tentando novamente em 2s...");
            await Task.Delay(2000, ct);
        }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                int fps = 20;
                int brightness = 80;
                string mode = "Status do PC";

                if (File.Exists(ConfigPath))
                {
                    using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(ConfigPath, ct));
                    var root = doc.RootElement;
                    if (root.TryGetProperty("fps", out var fProp) && fProp.TryGetInt32(out var fVal))
                        fps = Math.Clamp(fVal, 1, 30);
                    if (root.TryGetProperty("brightness", out var bProp) && bProp.TryGetInt32(out var bVal))
                        brightness = Math.Clamp(bVal, 0, 100);
                    if (root.TryGetProperty("mode", out var mProp))
                        mode = mProp.GetString() ?? mode;
                }

                if (!transport.IsConnected)
                {
                    Log("Transport desconectado; tentando reconectar...");
                    var ok = await transport.ConnectAsync(PortName, BaudRate);
                    brightnessApplied = false;
                    if (!ok)
                    {
                        await Task.Delay(1500, ct);
                        continue;
                    }
                    Log("Reconectado.");
                }

                if (!brightnessApplied)
                {
                    await transport.SetBrightnessAsync(brightness);
                    brightnessApplied = true;
                    Log($"Brilho aplicado: {brightness}%.");
                }

                if (File.Exists(LiveFramePath))
                {
                    byte[] jpg;
                    using (var fs = new FileStream(LiveFramePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        jpg = new byte[fs.Length];
                        int read = 0;
                        while (read < jpg.Length)
                        {
                            int n = await fs.ReadAsync(jpg.AsMemory(read, jpg.Length - read), ct);
                            if (n <= 0) break;
                            read += n;
                        }
                    }

                    if (jpg.Length > 2 && jpg.Length <= 60 * 1024)
                    {
                        var ok = await transport.SendJpegFrameAsync(jpg);
                        if (ok)
                        {
                            sentCount++;
                            if ((DateTime.UtcNow - lastLog).TotalSeconds >= 10)
                            {
                                lastLog = DateTime.UtcNow;
                                Log($"[INFO] Frames={sentCount}, JPEG={jpg.Length}B, porta={PortName}, modo={mode}");
                            }
                        }
                        else
                        {
                            Log("[WARN] SendJpegFrameAsync retornou false.");
                        }
                    }
                }

                await Task.Delay(Math.Max(33, 1000 / fps), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Log($"[ERR] {ex.Message}");
                try { await transport.DisconnectAsync(); } catch { }
                brightnessApplied = false;
                await Task.Delay(1500, ct);
            }
        }

        try { await transport.DisconnectAsync(); } catch { }
        Log("Host embutido encerrado.");
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        if (_loopTask is not null)
        {
            try { await _loopTask; } catch { }
        }
        _cts.Dispose();
    }
}
