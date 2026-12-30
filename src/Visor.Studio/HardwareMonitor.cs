using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace Visor.Studio;

public sealed class HardwareMonitor : IDisposable
{
    private readonly Computer _computer;
    private bool _disposed;

    public float CpuUsage { get; private set; }
    public float CpuTemp { get; private set; }
    public float CpuTempPackage { get; private set; }
    public float GpuUsage { get; private set; }
    public float GpuTemp { get; private set; }
    public float GpuHotSpot { get; private set; }
    public float VramUsed { get; private set; }
    public float VramTotal { get; private set; }
    public float RamUsed { get; private set; }
    public float RamTotal { get; private set; }
    public float RamPercent { get; private set; }
    public string ForegroundProcess { get; private set; } = "";
    public float ForegroundFps { get; private set; }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    private PerformanceCounter? _fpsCounter;
    private string _fpsCounterProcess = "";

    public HardwareMonitor()
    {
        _computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true };
        _computer.Open();
    }

    public void Update()
    {
        if (_disposed) return;

        // Processo em primeiro plano + FPS (best effort)
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd != IntPtr.Zero)
            {
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid != 0)
                {
                    var proc = Process.GetProcessById((int)pid);
                    var name = proc.ProcessName;
                    if (!string.IsNullOrEmpty(name))
                    {
                        ForegroundProcess = name;

                        // Tenta PerformanceCounter de FPS (categoria "GPU Engine" - Windows 10 1809+)
                        if (_fpsCounterProcess != name)
                        {
                            _fpsCounter?.Dispose();
                            _fpsCounter = null;
                            _fpsCounterProcess = name;
                            try
                            {
                                _fpsCounter = new PerformanceCounter("GPU Engine", "Utilization Percentage", "pid_" + pid + "_engtype_3D", true);
                            }
                            catch { _fpsCounter = null; }
                        }
                        if (_fpsCounter != null)
                        {
                            try { ForegroundFps = _fpsCounter.NextValue(); } catch { }
                        }
                    }
                }
            }
        }
        catch { }

        // CPU / GPU / RAM via LibreHardwareMonitor
        foreach (var hw in _computer.Hardware)
        {
            hw.Update();
            foreach (var sub in hw.SubHardware) sub.Update();

            if (hw.HardwareType == HardwareType.Cpu)
            {
                var loadSensor = hw.Sensors.FirstOrDefault(s =>
                    s.SensorType == SensorType.Load &&
                    s.Name.Equals("CPU Total", StringComparison.OrdinalIgnoreCase));
                if (loadSensor?.Value != null) CpuUsage = loadSensor.Value.Value;

                var tempSensors = hw.Sensors
                    .Where(s => s.SensorType == SensorType.Temperature && s.Value != null && s.Value.Value > 0)
                    .Where(s => !s.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (tempSensors.Any())
                {
                    var tctl = tempSensors.FirstOrDefault(s =>
                        s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase) ||
                        s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase));
                    var ccd = tempSensors.FirstOrDefault(s =>
                        s.Name.Contains("CCD", StringComparison.OrdinalIgnoreCase));
                    var pkg = tempSensors.FirstOrDefault(s =>
                        s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase));
                    var coreMax = tempSensors.FirstOrDefault(s =>
                        s.Name.Contains("Core (Max)", StringComparison.OrdinalIgnoreCase) ||
                        s.Name.Contains("Core Max", StringComparison.OrdinalIgnoreCase));

                    if (pkg?.Value != null) CpuTempPackage = pkg.Value.Value;
                    if (tctl?.Value != null) CpuTemp = tctl.Value.Value;
                    else if (ccd?.Value != null) CpuTemp = ccd.Value.Value;
                    else if (pkg?.Value != null) CpuTemp = pkg.Value.Value;
                    else if (coreMax?.Value != null) CpuTemp = coreMax.Value.Value;
                    else CpuTemp = tempSensors.Max(s => s.Value ?? 0);
                }
            }
            else if (hw.HardwareType == HardwareType.GpuNvidia ||
                     hw.HardwareType == HardwareType.GpuAmd ||
                     hw.HardwareType == HardwareType.GpuIntel)
            {
                var gpuSensors = hw.Sensors.Where(s => s.Value != null).ToList();

                var gpuLoad = gpuSensors.FirstOrDefault(s =>
                    s.SensorType == SensorType.Load &&
                    s.Name.Contains("GPU Core", StringComparison.OrdinalIgnoreCase));
                if (gpuLoad?.Value != null) GpuUsage = gpuLoad.Value.Value;

                var gpuCore = gpuSensors.FirstOrDefault(s =>
                    s.SensorType == SensorType.Temperature &&
                    s.Name.Contains("GPU Core", StringComparison.OrdinalIgnoreCase));
                if (gpuCore?.Value != null) GpuTemp = gpuCore.Value.Value;

                var hotSpot = gpuSensors.FirstOrDefault(s =>
                    s.SensorType == SensorType.Temperature &&
                    s.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase));
                if (hotSpot?.Value != null) GpuHotSpot = hotSpot.Value.Value;

                var vramUsed = gpuSensors.FirstOrDefault(s =>
                    s.SensorType == SensorType.SmallData &&
                    s.Name.Contains("GPU Memory Used", StringComparison.OrdinalIgnoreCase));
                if (vramUsed?.Value != null) VramUsed = vramUsed.Value.Value;

                var vramTotal = gpuSensors.FirstOrDefault(s =>
                    s.SensorType == SensorType.SmallData &&
                    s.Name.Contains("GPU Memory Total", StringComparison.OrdinalIgnoreCase));
                if (vramTotal?.Value != null) VramTotal = vramTotal.Value.Value;
            }
            else if (hw.HardwareType == HardwareType.Memory)
            {
                var memSensors = hw.Sensors.Where(s => s.Value != null).ToList();
                var used = memSensors.FirstOrDefault(s =>
                    s.SensorType == SensorType.Data &&
                    s.Name.Contains("Memory Used", StringComparison.OrdinalIgnoreCase));
                if (used?.Value != null) RamUsed = used.Value.Value;

                var avail = memSensors.FirstOrDefault(s =>
                    s.SensorType == SensorType.Data &&
                    s.Name.Contains("Memory Available", StringComparison.OrdinalIgnoreCase));
                if (avail?.Value != null) RamTotal = RamUsed + avail.Value.Value;

                var pct = memSensors.FirstOrDefault(s =>
                    s.SensorType == SensorType.Load &&
                    s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase));
                if (pct?.Value != null) RamPercent = pct.Value.Value;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        try { _computer.Close(); } catch { }
        try { _fpsCounter?.Dispose(); } catch { }
        _disposed = true;
    }
}
