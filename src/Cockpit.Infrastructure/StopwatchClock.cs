using System.Diagnostics;
using Cockpit.Application.Ports;

namespace Cockpit.Infrastructure;

/// <summary>Monotonic clock since app start.</summary>
public sealed class StopwatchClock : IClock
{
    private readonly Stopwatch _watch = Stopwatch.StartNew();
    public TimeSpan Now => _watch.Elapsed;
}
