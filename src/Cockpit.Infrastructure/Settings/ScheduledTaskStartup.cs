using System.Diagnostics;
using Cockpit.Application.Ports;

namespace Cockpit.Infrastructure.Settings;

/// <summary>
/// "Launch with Windows" through Task Scheduler (run level highest), because an elevated app
/// cannot start silently from the Run registry key.
/// </summary>
public sealed class ScheduledTaskStartup(string exePath) : IStartupRegistrar
{
    public const string TaskName = "Cockpit";

    public bool IsEnabled() => Run($"/query /tn {TaskName}") == 0;

    public void SetEnabled(bool on)
    {
        var code = on
            ? Run($"/create /tn {TaskName} /tr \"\\\"{exePath}\\\"\" /sc onlogon /ru \"{Environment.UserDomainName}\\{Environment.UserName}\" /it /rl highest /f")
            : IsEnabled() ? Run($"/delete /tn {TaskName} /f") : 0;
        if (code != 0) throw new InvalidOperationException($"schtasks failed with exit code {code}");
    }

    private static int Run(string args)
    {
        using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        p.WaitForExit(10_000);
        return p.HasExited ? p.ExitCode : -1;
    }
}
