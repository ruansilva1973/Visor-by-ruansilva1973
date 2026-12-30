using System.IO.Ports;
using Visor.Core.Contracts;

namespace Visor.Service.Services;

public sealed class SerialDisplayTransport : IDisplayTransport
{
    private SerialPort? _port;
    private readonly SemaphoreSlim _ioLock = new(1, 1);
    private readonly string _logPath;
    private CancellationTokenSource? _bgCts;
    private Task? _keepAliveTask;
    private DateTime _lastKeepAlive = DateTime.MinValue;
    private int _writeLogs;

    public string HeaderMode { get; set; } = "HongtaiWrapped";
    public bool Wrapped { get; set; } = true;
    public bool IsConnected => _port?.IsOpen == true;
    public string? CurrentPort => _port?.PortName;

    private static readonly byte[] AbortFrame = { 0xFF, 0xD9, 0xFF, 0xD9, 0x00, 0x00, 0x00, 0x00 };

    public SerialDisplayTransport()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "VisorByRuansilva1973");
        Directory.CreateDirectory(dir);
        _logPath = Path.Combine(dir, "serial.log");
    }

    private void Log(string msg)
    {
        try { File.AppendAllText(_logPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {msg}{Environment.NewLine}"); } catch { }
    }

    public IReadOnlyList<string> GetAvailablePorts()
        => SerialPort.GetPortNames().OrderBy(p => p).ToArray();

    private static byte[] BuildControlFrame(byte key, byte[]? payload = null)
    {
        var bodyPayload = payload ?? Array.Empty<byte>();
        ushort totalLen = (ushort)(bodyPayload.Length + 7);
        var body = new byte[5 + bodyPayload.Length];
        body[0] = 0x55;
        body[1] = 0xAA;
        body[2] = (byte)(totalLen & 0xFF);
        body[3] = (byte)((totalLen >> 8) & 0xFF);
        body[4] = key;
        bodyPayload.CopyTo(body, 5);

        int sum = 0;
        for (int i = 0; i < body.Length; i++) sum += body[i];
        ushort crc = (ushort)(sum & 0xFFFF);

        var frame = new byte[body.Length + 2];
        body.CopyTo(frame, 0);
        frame[^2] = (byte)(crc & 0xFF);
        frame[^1] = (byte)((crc >> 8) & 0xFF);
        return frame;
    }

    private static byte[] BuildImageFrame(byte[] jpeg, bool wrapped)
    {
        if (!wrapped) return jpeg;

        uint n = (uint)jpeg.Length;
        int sum = 0;
        for (int i = 0; i < jpeg.Length; i++) sum += jpeg[i];
        ushort crc = (ushort)(sum & 0xFFFF);

        var frame = new byte[4 + jpeg.Length + 2];
        frame[0] = (byte)(n & 0xFF);
        frame[1] = (byte)((n >> 8) & 0xFF);
        frame[2] = (byte)((n >> 16) & 0xFF);
        frame[3] = (byte)((n >> 24) & 0xFF);
        jpeg.CopyTo(frame, 4);
        frame[^2] = (byte)(crc & 0xFF);
        frame[^1] = (byte)((crc >> 8) & 0xFF);
        return frame;
    }

    public async Task<bool> ConnectAsync(string portName, int baudRate, CancellationToken ct = default)
    {
        await _ioLock.WaitAsync(ct);
        try
        {
            await DisconnectInternalAsync();
            var port = new SerialPort(portName, 2_000_000, Parity.None, 8, StopBits.One)
            {
                WriteTimeout = 3000,
                ReadTimeout = 200,
                DtrEnable = true,
                RtsEnable = true
            };
            port.Open();
            _port = port;
            _writeLogs = 0;

            port.DiscardInBuffer();
            await port.BaseStream.WriteAsync(BuildControlFrame(0x06), ct);
            await port.BaseStream.FlushAsync(ct);
            await Task.Delay(150, ct);

            if (port.BytesToRead > 0)
            {
                var rx = new byte[Math.Min(port.BytesToRead, 64)];
                int n = port.Read(rx, 0, rx.Length);
                Log($"INFO_RX {portName}: {BitConverter.ToString(rx, 0, n)}");
            }

            await port.BaseStream.WriteAsync(AbortFrame, ct);
            await port.BaseStream.FlushAsync(ct);
            await Task.Delay(150, ct);
            await port.BaseStream.WriteAsync(BuildControlFrame(0x11), ct);
            await port.BaseStream.FlushAsync(ct);
            _lastKeepAlive = DateTime.UtcNow;

            _bgCts = new CancellationTokenSource();
            _keepAliveTask = Task.Run(() => KeepAliveLoopAsync(_bgCts.Token));

            Log($"Conectado em {portName} @ 2000000 (Wrapped={Wrapped})");
            return true;
        }
        catch (Exception ex)
        {
            Log($"Falha ao abrir {portName}: {ex.Message}");
            await DisconnectInternalAsync();
            return false;
        }
        finally { _ioLock.Release(); }
    }

    private async Task KeepAliveLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(1500, ct);
                if ((DateTime.UtcNow - _lastKeepAlive).TotalSeconds < 1.3) continue;
                await _ioLock.WaitAsync(ct);
                try
                {
                    if (_port?.IsOpen == true)
                    {
                        await _port.BaseStream.WriteAsync(BuildControlFrame(0x11), ct);
                        await _port.BaseStream.FlushAsync(ct);
                        _lastKeepAlive = DateTime.UtcNow;
                    }
                }
                finally { _ioLock.Release(); }
            }
            catch (OperationCanceledException) { break; }
            catch { break; }
        }
    }

    public async Task SetBrightnessAsync(int value, CancellationToken ct = default)
    {
        await _ioLock.WaitAsync(ct);
        try
        {
            if (_port?.IsOpen != true) return;
            var clamped = (byte)Math.Clamp(value, 0, 100);
            await _port.BaseStream.WriteAsync(BuildControlFrame(0x03, new[] { clamped }), ct);
            await _port.BaseStream.FlushAsync(ct);
        }
        finally { _ioLock.Release(); }
    }

    public async Task DisconnectAsync()
    {
        await _ioLock.WaitAsync();
        try { await DisconnectInternalAsync(); }
        finally { _ioLock.Release(); }
    }

    private async Task DisconnectInternalAsync()
    {
        try { _bgCts?.Cancel(); } catch { }
        if (_keepAliveTask != null)
        {
            try { await _keepAliveTask; } catch { }
            _keepAliveTask = null;
        }
        _bgCts?.Dispose();
        _bgCts = null;

        if (_port != null)
        {
            try
            {
                if (_port.IsOpen)
                {
                    _port.BaseStream.Write(AbortFrame, 0, AbortFrame.Length);
                    _port.BaseStream.Flush();
                    _port.Close();
                }
            }
            catch { }
            try { _port.Dispose(); } catch { }
            _port = null;
        }
    }

    public async Task<bool> SendJpegFrameAsync(byte[] jpegBytes, CancellationToken ct = default)
    {
        if (jpegBytes.Length == 0) return false;
        await _ioLock.WaitAsync(ct);
        try
        {
            if (_port?.IsOpen != true) return false;

            bool wrapped = HeaderMode is not "RawJpeg";
            byte[] payload = BuildImageFrame(jpegBytes, wrapped);

            await _port.BaseStream.WriteAsync(payload, ct);
            await _port.BaseStream.FlushAsync(ct);
            _lastKeepAlive = DateTime.UtcNow;

            if (_port.BytesToRead > 0)
            {
                var rx = new byte[Math.Min(_port.BytesToRead, 64)];
                int n = portReadSafe(rx);
                if (n > 0) Log($"RX {_port.PortName}: {BitConverter.ToString(rx, 0, n)}");
            }

            if (_writeLogs < 5 || _writeLogs % 500 == 0)
                Log($"TX {_port.PortName} wrapped={wrapped} payload={payload.Length}B soi={jpegBytes[0]:X2}{jpegBytes[1]:X2}");
            _writeLogs++;
            return true;
        }
        catch (Exception ex)
        {
            Log($"Erro envio {_port?.PortName}: {ex.Message}");
            await DisconnectInternalAsync();
            return false;
        }
        finally { _ioLock.Release(); }
    }

    private int portReadSafe(byte[] rx)
    {
        try { return _port!.Read(rx, 0, rx.Length); } catch { return 0; }
    }

    public void Dispose()
    {
        DisconnectInternalAsync().GetAwaiter().GetResult();
        _ioLock.Dispose();
    }
}
