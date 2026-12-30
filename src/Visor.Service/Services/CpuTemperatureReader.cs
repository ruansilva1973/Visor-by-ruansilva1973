using System.Management;
using System.Reflection;

namespace Visor.Service.Services;

public static class CpuTemperatureReader
{
    public static double? TryReadCelsius()
    {
        // Tentativa 1: WMI ThermalZone (quando suportado pela placa-mãe/BIOS)
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            foreach (ManagementObject obj in searcher.Get())
            {
                var raw = Convert.ToDouble(obj["CurrentTemperature"]);
                var celsius = (raw / 10.0) - 273.15;
                if (celsius > 5 && celsius < 125)
                    return Math.Round(celsius, 1);
            }
        }
        catch { }

        // Tentativa 2: LibreHardwareMonitorLib opcional (se copiada para a pasta do Service)
        try
        {
            var dllPath = Path.Combine(AppContext.BaseDirectory, "LibreHardwareMonitorLib.dll");
            if (!File.Exists(dllPath)) return null;

            var asm = Assembly.LoadFrom(dllPath);
            var computerType = asm.GetType("LibreHardwareMonitor.Hardware.Computer");
            var hardwareEnum = asm.GetType("LibreHardwareMonitor.Hardware.HardwareType");
            var sensorEnum = asm.GetType("LibreHardwareMonitor.Hardware.SensorType");
            if (computerType == null || hardwareEnum == null || sensorEnum == null) return null;

            dynamic computer = Activator.CreateInstance(computerType)!;
            computer.IsCpuEnabled = true;
            computer.Open();
            try
            {
                foreach (dynamic hw in computer.Hardware)
                {
                    hw.Update();
                    foreach (dynamic sensor in hw.Sensors)
                    {
                        if (sensor.SensorType.ToString() == "Temperature" && sensor.Value != null)
                        {
                            double val = Convert.ToDouble(sensor.Value);
                            if (val > 5 && val < 125)
                                return Math.Round(val, 1);
                        }
                    }
                }
            }
            finally
            {
                computer.Close();
            }
        }
        catch { }

        return null;
    }
}
