using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Visor.Service.Services;

const string ConfigPath    = @"C:\ProgramData\VisorByRuansilva1973\config.json";
const string LiveFramePath = @"C:\ProgramData\VisorByRuansilva1973\live_frame.jpg";
const string LogPath       = @"C:\ProgramData\VisorByRuansilva1973\service.log";
const string PortName      = "COM3";
const int    BaudRate      = 2_000_000;

Directory.CreateDirectory(@"C:\ProgramData\VisorByRuansilva1973");

void Log(string msg)
{
    try { File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {msg}{Environment.NewLine}"); }
    catch { }
}

Log("Service iniciado. Transport=SerialDisplayTransport (HeaderMode=HongtaiWrapped, wrapped=True)");

using var transport = new SerialDisplayTransport
{
    HeaderMode = "HongtaiWrapped",
    Wrapped    = true
};

long sentCount = 0;
DateTime lastLog = DateTime.MinValue;
bool brightnessApplied = false;

// Conexão inicial (com retry)
while (!transport.IsConnected)
{
    var ok = await transport.ConnectAsync(PortName, BaudRate);
    if (ok)
    {
        Log($"Conectado em {PortName} @ {BaudRate} via SerialDisplayTransport.");
        break;
    }
    Log($"Falha ao conectar em {PortName}; tentando novamente em 2s...");
    await Task.Delay(2000);
}

while (true)
{
    try
    {
        // --- 1. Ler config ---
        int fps = 20;
        int brightness = 80;
        string mode = "Status do PC";
        if (File.Exists(ConfigPath))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(ConfigPath));
            var root = doc.RootElement;
            if (root.TryGetProperty("fps", out var fProp) && fProp.TryGetInt32(out var fVal))
                fps = Math.Clamp(fVal, 1, 30);
            if (root.TryGetProperty("brightness", out var bProp) && bProp.TryGetInt32(out var bVal))
                brightness = Math.Clamp(bVal, 0, 100);
            if (root.TryGetProperty("mode", out var mProp))
                mode = mProp.GetString() ?? mode;
        }

        // --- 2. Reconexão automática ---
        if (!transport.IsConnected)
        {
            Log("Transport desconectado; tentando reconectar...");
            var ok = await transport.ConnectAsync(PortName, BaudRate);
            brightnessApplied = false;
            if (!ok)
            {
                await Task.Delay(1500);
                continue;
            }
            Log("Reconectado.");
        }

        // --- 3. Brilho (aplica uma vez após conectar) ---
        if (!brightnessApplied)
        {
            await transport.SetBrightnessAsync(brightness);
            brightnessApplied = true;
            Log($"Brilho aplicado: {brightness}%.");
        }

        // --- 4. Enviar frame ---
        if (File.Exists(LiveFramePath))
        {
            byte[] jpg;
            using (var fs = new FileStream(LiveFramePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                jpg = new byte[fs.Length];
                int read = 0;
                while (read < jpg.Length)
                {
                    int n = fs.Read(jpg, read, jpg.Length - read);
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
                        Log($"[INFO] Frames enviados={sentCount}, ultimoJPEG={jpg.Length}B, porta={PortName}, modo={mode}, header=HongtaiWrapped");
                    }
                }
                else
                {
                    Log("[WARN] SendJpegFrameAsync retornou false.");
                }
            }
        }

        await Task.Delay(Math.Max(33, 1000 / fps));
    }
    catch (Exception ex)
    {
        Log($"[ERR] {ex.Message}");
        try { await transport.DisconnectAsync(); } catch { }
        brightnessApplied = false;
        await Task.Delay(1500);
    }
}
