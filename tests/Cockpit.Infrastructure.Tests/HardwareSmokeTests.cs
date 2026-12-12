using Cockpit.Infrastructure.Sensors;

namespace Cockpit.Infrastructure.Tests;

/// <summary>Runs against the real machine. Excluded from the default run: dotnet test --filter Category=Hardware</summary>
[Trait("Category", "Hardware")]
public class HardwareSmokeTests
{
    [Fact]
    public void RealSensors_ProduceGpuAndMemory()
    {
        using var source = new LhmSensorSource();
        var s = source.Read();
        Assert.NotNull(s.Gpu.TempC);
        Assert.NotNull(s.Memory.UsedGb);
        Assert.NotNull(s.Cpu.LoadPct);
    }

    [Fact]
    public void WindowsStats_ReadCommitAndAdapters()
    {
        using var w = new WindowsStats();
        var r = w.Read();
        Assert.NotNull(r.CommittedGb);
        Assert.NotEmpty(r.ActiveAdapters);
    }
}
