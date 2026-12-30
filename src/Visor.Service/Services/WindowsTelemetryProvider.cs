using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Visor.Core.Contracts;
using Visor.Core.Models;

namespace Visor.Service.Services;

public sealed class WindowsTelemetryProvider : ITelemetryProvider
{
    private long _prevIdle, _prevKernel, _prevUser;
    private bool _hasCpuSample;

    public TelemetrySnapshot ReadSnapshot()
    {
        return new TelemetrySnapshot
        {
            CpuUsagePercent = ReadCpuPercent(),
            RamUsagePercent = ReadRamPercent(),
            CpuTempCelsius = TryReadCpuTempFromWmi(),
            CapturedAt = DateTime.Now
        };
    }

    private float ReadCpuPercent()
    {
        if (!GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
            return 0f;

        long idle = ToInt64(idleFt);
        long kernel = ToInt64(kernelFt);
        long user = ToInt64(userFt);

        if (!_hasCpuSample)
        {
            _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
            _hasCpuSample = true;
            return 0f;
        }

        var dIdle = idle - _prevIdle;
        var dKernel = kernel - _prevKernel;
        var dUser = user - _prevUser;
        _prevIdle = idle; _prevKernel = kernel; _prevUser = user;

        var total = dKernel + dUser;
        if (total <= 0) return 0f;
        var busy = total - dIdle;
        return Math.Clamp((float)(busy * 100.0 / total), 0f, 100f);
    }

    private static long ToInt64(FILETIME ft)
        => ((long)(uint)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;

    private static float ReadRamPercent()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref status))
            return status.dwMemoryLoad;
        return 0f;
    }

    private static float? TryReadCpuTempFromWmi()
    {
        string[] namespaces = { @"root\LibreHardwareMonitor", @"root\OpenHardwareMonitor" };
        foreach (var ns in namespaces)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    ns,
                    "SELECT Name, Value FROM Sensor WHERE SensorType='Temperature'");
                foreach (ManagementObject obj in searcher.Get())
                {
                    var name = obj["Name"]?.ToString() ?? string.Empty;
                    if (name.Contains("CPU", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Package", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Core", StringComparison.OrdinalIgnoreCase))
                    {
                        if (obj["Value"] != null && float.TryParse(obj["Value"].ToString(), out var val) && val > 0)
                            return val;
                    }
                }
            }
            catch { }
        }
        return null;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    public void Dispose() { }
}
