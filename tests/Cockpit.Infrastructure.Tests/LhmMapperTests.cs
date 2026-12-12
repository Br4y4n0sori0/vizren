using System.Text.Json;
using Cockpit.Infrastructure.Sensors;

namespace Cockpit.Infrastructure.Tests;

public class LhmMapperTests
{
    private static List<SensorSample> Load(string file) =>
        JsonSerializer.Deserialize<List<SensorSample>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", file)))!;

    private static readonly WindowsStatsReading Stats = new(
        CommittedGb: 30, CommitLimitGb: 55, CachedGb: 12, RamSpeedMts: 3200, DiskResponseMs: 0.4,
        ActiveAdapters: [new ActiveAdapter("Ethernet 2", 2.5)]);

    private static List<SensorSample> Real() => Load("lhm-nonadmin-real.json");

    // Non-admin snapshot merged with the admin-only sensors (admin values replace real ones of the same key).
    private static List<SensorSample> Admin()
    {
        var admin = Load("lhm-admin-assumed.json");
        var keys = admin.Select(a => (a.HardwareType, a.SensorType, a.SensorName)).ToHashSet();
        return Real().Where(r => !keys.Contains((r.HardwareType, r.SensorType, r.SensorName))).Concat(admin).ToList();
    }

    [Fact]
    public void Map_GpuFromRealDump()
    {
        var s = LhmMapper.Map(Real(), Stats);
        Assert.Equal(50, s.Gpu.TempC);
        Assert.Equal(50, s.Gpu.HotspotC);
        Assert.Equal(14.2, s.Gpu.LoadPct!.Value, 1);   // D3D 3D, as Task Manager shows
        Assert.Equal(20, s.Gpu.PowerW);
        Assert.Equal(203, s.Gpu.ClockMhz);
        Assert.Equal(3217 / 1024.0, s.Gpu.VramUsedGb!.Value, 2);
        Assert.Equal(8176 / 1024.0, s.Gpu.VramTotalGb!.Value, 2);
    }

    [Fact]
    public void Map_WithoutDriver_CpuZerosBecomeNull()
    {
        var s = LhmMapper.Map(Real(), Stats);
        Assert.Null(s.Cpu.TempC);
        Assert.Null(s.Cpu.PowerW);
        Assert.Null(s.Cpu.ClockMhz);
        Assert.Equal(74.38, s.Cpu.LoadPct!.Value, 2);
    }

    [Fact]
    public void Map_ThreadLoads_Has16InOrder()
    {
        var s = LhmMapper.Map(Real(), Stats);
        Assert.Equal(16, s.Cpu.ThreadLoadPct.Count);
        Assert.Equal(81.69, s.Cpu.ThreadLoadPct[0]!.Value, 2);
        Assert.Equal(76.06, s.Cpu.ThreadLoadPct[15]!.Value, 2);
    }

    [Fact]
    public void Map_MemoryFromTotalMemoryNotVirtual()
    {
        var s = LhmMapper.Map(Real(), Stats);
        Assert.Equal(22.28, s.Memory.UsedGb!.Value, 2);
        Assert.Equal(47.88, s.Memory.TotalGb!.Value, 2);
        Assert.Equal(30, s.Memory.CommittedGb);
        Assert.Equal(3200, s.Memory.SpeedMts);
    }

    [Fact]
    public void Map_OnlyActivePhysicalAdapters_InMbps()
    {
        var s = LhmMapper.Map(Real(), Stats);
        var net = Assert.Single(s.Networks);
        Assert.Equal("Ethernet 2", net.Name);
        Assert.Equal(7245.9478 * 8 / 1e6, net.RecvMbps!.Value, 4);
        Assert.Equal(22862.047 * 8 / 1e6, net.SendMbps!.Value, 4);
        Assert.Equal(2.5, net.LinkGbps);
    }

    [Fact]
    public void Map_GpuZeroRpm_IsKept()
    {
        var s = LhmMapper.Map(Real(), Stats);
        var gpu = Assert.Single(s.Fans, f => f.Label == "GPU");
        Assert.Equal(0, gpu.Rpm);
    }

    [Fact]
    public void Map_CpuTempWithDriver()
    {
        var s = LhmMapper.Map(Admin(), Stats);
        Assert.Equal(66.5, s.Cpu.TempC!.Value, 2);
        Assert.Equal(78.2, s.Cpu.PowerW!.Value, 2);
        Assert.Equal(4410, s.Cpu.ClockMhz);
    }

    [Fact]
    public void Map_FansLabeled()
    {
        var s = LhmMapper.Map(Admin(), Stats);
        Assert.Equal(new[] { "CPU", "GPU", "CASE", "CASE 2" }, s.Fans.Select(f => f.Label));
        Assert.Equal(1403, s.Fans[0].Rpm);
        Assert.Equal(900, s.Fans[2].Rpm);
    }

    [Fact]
    public void Map_MissingFan_IsOmitted()
    {
        var s = LhmMapper.Map(Admin(), Stats);
        Assert.DoesNotContain(s.Fans, f => f.Rpm == 0 && f.Label != "GPU");
    }

    [Fact]
    public void Map_Storage_InMBs()
    {
        var s = LhmMapper.Map(Admin(), Stats);
        var d = Assert.Single(s.Disks);
        Assert.Equal("Samsung SSD 980 1TB", d.Name);
        Assert.Equal(50, d.ReadMBs);
        Assert.Equal(10, d.WriteMBs);
        Assert.Equal(12, d.ActivePct);
        Assert.Equal(44, d.TempC);
        Assert.Equal(0.4, d.ResponseMs);
    }

    [Fact]
    public void Map_NonFiniteValues_AreNull()
    {
        var samples = new List<SensorSample> { new("GpuAmd", "GPU", "Temperature", "GPU Core", float.NaN) };
        Assert.Null(LhmMapper.Map(samples, Stats).Gpu.TempC);
    }

    [Fact]
    public void Map_Empty_IsAllNull()
    {
        var s = LhmMapper.Map([], Stats with { ActiveAdapters = [] });
        Assert.Null(s.Gpu.TempC);
        Assert.Empty(s.Fans);
        Assert.Empty(s.Networks);
    }
    [Fact]
    public void Map_HybridGraphics_PicksGpuWithMostVram()
    {
        var samples = new List<SensorSample>
        {
            new("GpuAmd", "AMD Radeon(TM) Graphics", "SmallData", "GPU Memory Total", 512),
            new("GpuAmd", "AMD Radeon(TM) Graphics", "Temperature", "GPU Core", 45),
            new("GpuNvidia", "NVIDIA GeForce RTX 4070", "SmallData", "GPU Memory Total", 12282),
            new("GpuNvidia", "NVIDIA GeForce RTX 4070", "Temperature", "GPU Core", 62),
        };
        Assert.Equal(62, LhmMapper.Map(samples, Stats).Gpu.TempC);
    }
}
