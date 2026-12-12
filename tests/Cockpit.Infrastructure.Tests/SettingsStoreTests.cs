using Cockpit.Application;
using Cockpit.Infrastructure.Settings;

namespace Cockpit.Infrastructure.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cockpit-tests-" + Guid.NewGuid().ToString("N"));
    private string PathFile => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var s = new JsonSettingsStore(PathFile).Load();
        Assert.Equal(Cockpit.Application.Settings.Default, s);
        Assert.Equal((75, 84), (s.Thresholds.GpuTemp.Warn, s.Thresholds.GpuTemp.Hot));
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var store = new JsonSettingsStore(PathFile);
        var custom = Cockpit.Application.Settings.Default with
        {
            MonitorDeviceName = @"\\.\DISPLAY2",
            RefreshMs = 1000,
            Thresholds = Thresholds.Default with { GpuTemp = new(70, 80, 3) },
            Placement = new WindowPlacement(2560, 0, 1280, 720),
        };
        store.Save(custom);
        Assert.Equal(custom, store.Load());
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaultsAndBacksUp()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(PathFile, "{ not json");
        var s = new JsonSettingsStore(PathFile).Load();
        Assert.Equal(Cockpit.Application.Settings.Default, s);
        Assert.True(File.Exists(PathFile + ".bak"));
    }

    [Fact]
    public void Load_PartialFile_FillsDefaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(PathFile, """{ "alwaysOnTop": false }""");
        var s = new JsonSettingsStore(PathFile).Load();
        Assert.False(s.AlwaysOnTop);
        Assert.Equal(500, s.RefreshMs);
        Assert.Equal(Thresholds.Default, s.Thresholds);
        Assert.True(s.AutoDetectGames);
    }
}
