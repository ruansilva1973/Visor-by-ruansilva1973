using Visor.Core.Models;
namespace Visor.Core.Contracts;

public interface IMediaPipeline
{
    byte[] RenderJpegFrame(string? mediaPath, AppConfig config, TelemetrySnapshot? telemetry, int animationFrameIndex = 0);
}
