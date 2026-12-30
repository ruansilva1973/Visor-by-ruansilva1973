namespace Visor.Core.Contracts;

public interface IDisplayTransport : IDisposable
{
    bool IsConnected { get; }
    string? CurrentPort { get; }
    IReadOnlyList<string> GetAvailablePorts();
    Task<bool> ConnectAsync(string portName, int baudRate, CancellationToken ct = default);
    Task DisconnectAsync();
    Task<bool> SendJpegFrameAsync(byte[] jpegBytes, CancellationToken ct = default);
}
