// Dumps the flattened LibreHardwareMonitor sensor tree as JSON (fixture capture for LhmMapper tests).
// Run elevated with PawnIO installed for the complete list: dotnet run --project tools/Cockpit.SensorDump > out.json
using System.Text.Json;
using LibreHardwareMonitor.Hardware;

var computer = new Computer
{
    IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true,
    IsMotherboardEnabled = true, IsStorageEnabled = true, IsNetworkEnabled = true,
};
computer.Open();
var samples = new List<object>();
for (int pass = 0; pass < 2; pass++)
{
    samples.Clear();
    foreach (var hw in computer.Hardware) Visit(hw);
    Thread.Sleep(1000);
}
Console.WriteLine(JsonSerializer.Serialize(samples, new JsonSerializerOptions { WriteIndented = true }));
computer.Close();

void Visit(IHardware hw)
{
    hw.Update();
    foreach (var sub in hw.SubHardware) Visit(sub);
    foreach (var s in hw.Sensors)
        samples.Add(new { HardwareType = hw.HardwareType.ToString(), HardwareName = hw.Name, SensorType = s.SensorType.ToString(), SensorName = s.Name, Value = s.Value is float v && float.IsFinite(v) ? v : (float?)null });
}
