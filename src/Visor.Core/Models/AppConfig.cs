namespace Visor.Core.Models;

public sealed class AppConfig
{
    public string BrandTitle { get; set; } = "Visor by ruansilva1973";
    public AppLanguage Language { get; set; } = AppLanguage.PtBr;
    public string? ComPort { get; set; }
    public int BaudRate { get; set; } = 115200;
    public int ScreenWidth { get; set; } = 320;
    public int ScreenHeight { get; set; } = 240;
    public DisplayMode Mode { get; set; } = DisplayMode.StatsOverMedia;
    public FitMode DefaultFitMode { get; set; } = FitMode.Fill;
    public ScreenRotation Rotation { get; set; } = ScreenRotation.Deg0;
    public int Brightness { get; set; } = 80;
    public int SecondsPerMedia { get; set; } = 5;
    public int TargetFps { get; set; } = 8;
    public int MaxFrameKb { get; set; } = 60;
    public string ProtocolHeaderMode { get; set; } = "RawJpeg"; // RawJpeg | Len32BE | Len32LE | MagicHongtai
    public bool StartWithWindows { get; set; } = false;
    public bool IsPaused { get; set; } = false;
    public bool ShufflePlaylist { get; set; } = false;
    public bool ShowCpuUsage { get; set; } = true;
    public bool ShowCpuTemp { get; set; } = true;
    public bool ShowRamUsage { get; set; } = true;
    public bool ShowGpuInfo { get; set; } = false;
    public bool ShowClock { get; set; } = true;
    public string? SingleMediaPath { get; set; }
    public List<MediaItem> Playlist { get; set; } = new();
    public string? DonationUrl { get; set; }
}

