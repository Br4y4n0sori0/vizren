namespace Cockpit.Domain.Rules;

public enum AppMode { Gaming, Work, Idle }

/// <summary>Gaming when a game is active; Idle after sustained low load; Work otherwise.</summary>
public sealed class ModeDecider
{
    public const double IdleLoadPct = 10;
    public static readonly TimeSpan IdleAfter = TimeSpan.FromSeconds(10);

    private TimeSpan? _lowSince;

    public AppMode Decide(TimeSpan now, bool gameActive, double? cpuLoad, double? gpuLoad)
    {
        var low = cpuLoad < IdleLoadPct && gpuLoad < IdleLoadPct;
        _lowSince = low ? _lowSince ?? now : null;

        if (gameActive) return AppMode.Gaming;
        return _lowSince is { } since && now - since >= IdleAfter ? AppMode.Idle : AppMode.Work;
    }
}
