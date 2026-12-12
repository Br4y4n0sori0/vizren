using Cockpit.Domain.Metrics;
using Cockpit.Domain.Rules;

namespace Cockpit.Application.Ports;

public interface ISensorSource
{
    HardwareSnapshot Read();
    bool DriverAvailable { get; }
}

public interface IFpsSource
{
    /// <summary>Start tracking a process (null stops tracking).</summary>
    void Track(int? processId);
    FpsReading? Current();
}

public sealed record GameCandidate(int ProcessId, string ExeName);

public interface IGameCandidateDetector
{
    GameCandidate? Poll(double? gpuLoad);
}

public interface IDevToolScanner
{
    IReadOnlyList<string> TopDevTools(int count);
}

public interface IUiSink
{
    void Publish(UiFrame frame);
}

public interface IClock
{
    TimeSpan Now { get; }
}

public interface ISettingsStore
{
    Settings Load();
    void Save(Settings settings);
}

public interface IStartupRegistrar
{
    bool IsEnabled();
    void SetEnabled(bool on);
}
