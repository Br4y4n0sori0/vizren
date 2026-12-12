using System.ServiceProcess;
using Cockpit.Application.Ports;
using Cockpit.Domain.Metrics;
using LibreHardwareMonitor.Hardware;

namespace Cockpit.Infrastructure.Sensors;

/// <summary>Detects the PawnIO kernel driver (required for CPU temperature, power and board fans).</summary>
public static class PawnIoProbe
{
    public const string ServiceName = "PawnIO";
    public const string DownloadUrl = "https://pawnio.eu/";

    public static bool IsInstalled()
    {
        try { return ServiceController.GetDevices().Concat(ServiceController.GetServices()).Any(s => s.ServiceName.Equals(ServiceName, StringComparison.OrdinalIgnoreCase)); }
        catch { return false; }
    }
}

/// <summary>Reads all sensors through LibreHardwareMonitor and maps them to a snapshot.</summary>
public sealed class LhmSensorSource : ISensorSource, IDisposable
{
    private readonly Computer _computer;
    private readonly WindowsStats _windows = new();
    private readonly List<SensorSample> _buffer = new(400);

    public LhmSensorSource()
    {
        DriverAvailable = PawnIoProbe.IsInstalled();
        _computer = new Computer
        {
            IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true,
            IsMotherboardEnabled = true, IsStorageEnabled = true, IsNetworkEnabled = true,
        };
        _computer.Open();
    }

    public bool DriverAvailable { get; }

    public HardwareSnapshot Read()
    {
        _buffer.Clear();
        foreach (var hw in _computer.Hardware) Visit(hw);
        return LhmMapper.Map(_buffer, _windows.Read());
    }

    private void Visit(IHardware hw)
    {
        hw.Update();
        foreach (var sub in hw.SubHardware) Visit(sub);
        foreach (var s in hw.Sensors)
            _buffer.Add(new SensorSample(hw.HardwareType.ToString(), hw.Name, s.SensorType.ToString(), s.Name, s.Value));
    }

    public void Dispose()
    {
        _computer.Close();
        _windows.Dispose();
    }
}
