namespace Visor.Core.Models;

public sealed class TelemetrySnapshot
{
    public float CpuUsagePercent { get; set; }
    public float? CpuTempCelsius { get; set; }
    public float RamUsagePercent { get; set; }
    public float? GpuUsagePercent { get; set; }
    public float? GpuTempCelsius { get; set; }
    public DateTime CapturedAt { get; set; } = DateTime.Now;
}
