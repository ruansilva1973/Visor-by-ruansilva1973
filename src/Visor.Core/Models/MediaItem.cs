namespace Visor.Core.Models;

public sealed class MediaItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FilePath { get; set; } = string.Empty;
    public int DurationSeconds { get; set; } = 5;
    public FitMode FitMode { get; set; } = FitMode.Fill;
}
