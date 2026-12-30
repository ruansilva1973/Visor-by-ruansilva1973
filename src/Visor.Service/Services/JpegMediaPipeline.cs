using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Visor.Core.Contracts;
using Visor.Core.Models;

namespace Visor.Service.Services;

public sealed class JpegMediaPipeline : IMediaPipeline
{
    public byte[] RenderJpegFrame(
        string? mediaPath,
        AppConfig config,
        TelemetrySnapshot? telemetry,
        int animationFrameIndex = 0)
    {
        int w = Math.Max(64, config.ScreenWidth);
        int h = Math.Max(64, config.ScreenHeight);

        using var canvas = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(canvas);
        g.CompositingQuality = CompositingQuality.HighSpeed;
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.SmoothingMode = SmoothingMode.None;
        g.Clear(Color.Black);

        bool drawMedia = config.Mode is DisplayMode.Playlist or DisplayMode.SingleMedia or DisplayMode.StatsOverMedia;
        if (drawMedia && !string.IsNullOrWhiteSpace(mediaPath) && File.Exists(mediaPath))
        {
            try
            {
                using var src = Image.FromFile(mediaPath);
                if (ImageAnimator.CanAnimate(src))
                {
                    var dim = new FrameDimension(src.FrameDimensionsList[0]);
                    int count = Math.Max(1, src.GetFrameCount(dim));
                    src.SelectActiveFrame(dim, animationFrameIndex % count);
                }
                DrawFittedImage(g, src, w, h, config.DefaultFitMode);
            }
            catch { }
        }

        if (config.Mode == DisplayMode.Clock)
        {
            DrawCenteredText(g, DateTime.Now.ToString("HH:mm:ss"), 34, w, h);
        }
        else if (config.Mode == DisplayMode.LivePcStats || config.Mode == DisplayMode.StatsOverMedia)
        {
            DrawTelemetryOverlay(g, config, telemetry, w, h, config.Mode == DisplayMode.StatsOverMedia);
        }

        ApplyRotation(canvas, config.Rotation);
        ApplyBrightness(canvas, config.Brightness);

        int maxBytes = Math.Clamp(config.MaxFrameKb, 8, 60) * 1024;
        return EncodeJpegUnderLimit(canvas, maxBytes);
    }

    private static void DrawFittedImage(Graphics g, Image src, int w, int h, FitMode mode)
    {
        if (mode == FitMode.Stretch)
        {
            g.DrawImage(src, 0, 0, w, h);
            return;
        }
        float scale = mode == FitMode.Fill
            ? Math.Max((float)w / src.Width, (float)h / src.Height)
            : Math.Min((float)w / src.Width, (float)h / src.Height);
        int dw = Math.Max(1, (int)(src.Width * scale));
        int dh = Math.Max(1, (int)(src.Height * scale));
        int dx = (w - dw) / 2;
        int dy = (h - dh) / 2;
        g.DrawImage(src, dx, dy, dw, dh);
    }

    private static void DrawCenteredText(Graphics g, string text, float size, int w, int h)
    {
        using var font = new Font("Segoe UI", size, FontStyle.Bold);
        using var brush = new SolidBrush(Color.White);
        var sz = g.MeasureString(text, font);
        g.DrawString(text, font, brush, (w - sz.Width) / 2f, (h - sz.Height) / 2f);
    }

    private static void DrawTelemetryOverlay(
        Graphics g, AppConfig cfg, TelemetrySnapshot? t, int w, int h, bool overlayBar)
    {
        var parts = new List<string>();
        if (t != null)
        {
            if (cfg.ShowCpuUsage) parts.Add($"CPU {t.CpuUsagePercent:0}%");
            if (cfg.ShowCpuTemp) parts.Add(t.CpuTempCelsius.HasValue ? $"T {t.CpuTempCelsius:0.0}C" : "");
            if (cfg.ShowRamUsage) parts.Add($"RAM {t.RamUsagePercent:0}%");
        }
        if (cfg.ShowClock) parts.Add(DateTime.Now.ToString("HH:mm"));
        if (parts.Count == 0) return;

        var line = string.Join(" | ", parts);
        using var font = new Font("Consolas", 11, FontStyle.Bold);
        if (overlayBar)
        {
            using var bg = new SolidBrush(Color.FromArgb(190, 0, 0, 0));
            g.FillRectangle(bg, 0, h - 26, w, 26);
            g.DrawString(line, font, Brushes.White, 6, h - 22);
        }
        else
        {
            g.DrawString(line, font, Brushes.LimeGreen, 12, 24);
        }
    }

    private static void ApplyRotation(Bitmap bmp, ScreenRotation rot)
    {
        var flip = rot switch
        {
            ScreenRotation.Deg90 => RotateFlipType.Rotate90FlipNone,
            ScreenRotation.Deg180 => RotateFlipType.Rotate180FlipNone,
            ScreenRotation.Deg270 => RotateFlipType.Rotate270FlipNone,
            _ => RotateFlipType.RotateNoneFlipNone
        };
        if (flip != RotateFlipType.RotateNoneFlipNone)
            bmp.RotateFlip(flip);
    }

    private static void ApplyBrightness(Bitmap bmp, int brightness)
    {
        int b = Math.Clamp(brightness, 0, 100);
        if (b == 100) return;
        float factor = b / 100f;
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
        try
        {
            unsafe
            {
                byte* ptr = (byte*)data.Scan0;
                int total = data.Stride * bmp.Height;
                for (int i = 0; i < total; i++)
                    ptr[i] = (byte)Math.Clamp((int)(ptr[i] * factor), 0, 255);
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    private static byte[] EncodeJpegUnderLimit(Bitmap bmp, int maxBytes)
    {
        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg");
        long quality = 85;
        byte[] result = Array.Empty<byte>();
        while (quality >= 25)
        {
            using var ms = new MemoryStream();
            using var ep = new EncoderParameters(1);
            ep.Param[0] = new EncoderParameter(Encoder.Quality, quality);
            bmp.Save(ms, codec, ep);
            result = ms.ToArray();
            if (result.Length <= maxBytes) break;
            quality -= 10;
        }
        return result;
    }
}

