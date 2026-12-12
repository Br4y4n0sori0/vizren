using System.Diagnostics;
using System.Text;
using System.Xml.Linq;
using Cockpit.Application.Ports;

namespace Cockpit.Infrastructure.Settings;

/// <summary>
/// "Launch with Windows" through Task Scheduler (run level highest), because an elevated app
/// cannot start silently from the Run registry key. The task is created from XML so it has
/// no 72 h execution limit and is not blocked or stopped on battery power.
/// </summary>
public sealed class ScheduledTaskStartup(string exePath) : IStartupRegistrar
{
    public const string TaskName = "Cockpit";
    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    public bool IsEnabled() => Run($"/query /tn {TaskName}") == 0;

    public void SetEnabled(bool on)
    {
        int code;
        if (on)
        {
            var file = Path.Combine(Path.GetTempPath(), $"cockpit-task-{Guid.NewGuid():N}.xml");
            try
            {
                // Task Scheduler expects UTF-16 XML files.
                File.WriteAllText(file, BuildTaskXml(exePath, $"{Environment.UserDomainName}\\{Environment.UserName}"), Encoding.Unicode);
                code = Run($"/create /tn {TaskName} /xml \"{file}\" /f");
            }
            finally
            {
                File.Delete(file);
            }
        }
        else
        {
            code = IsEnabled() ? Run($"/delete /tn {TaskName} /f") : 0;
        }
        if (code != 0) throw new InvalidOperationException($"schtasks failed with exit code {code}");
    }

    public static string BuildTaskXml(string exePath, string userId)
    {
        var doc = new XDocument(
            new XElement(Ns + "Task", new XAttribute("version", "1.2"),
                new XElement(Ns + "RegistrationInfo", new XElement(Ns + "Description", "Starts Cockpit at sign-in.")),
                new XElement(Ns + "Triggers",
                    new XElement(Ns + "LogonTrigger",
                        new XElement(Ns + "Enabled", "true"),
                        new XElement(Ns + "UserId", userId))),
                new XElement(Ns + "Principals",
                    new XElement(Ns + "Principal", new XAttribute("id", "Author"),
                        new XElement(Ns + "UserId", userId),
                        new XElement(Ns + "LogonType", "InteractiveToken"),
                        new XElement(Ns + "RunLevel", "HighestAvailable"))),
                new XElement(Ns + "Settings",
                    new XElement(Ns + "MultipleInstancesPolicy", "IgnoreNew"),
                    new XElement(Ns + "DisallowStartIfOnBatteries", "false"),
                    new XElement(Ns + "StopIfGoingOnBatteries", "false"),
                    new XElement(Ns + "AllowHardTerminate", "true"),
                    new XElement(Ns + "StartWhenAvailable", "false"),
                    new XElement(Ns + "IdleSettings",
                        new XElement(Ns + "StopOnIdleEnd", "false"),
                        new XElement(Ns + "RestartOnIdle", "false")),
                    new XElement(Ns + "Enabled", "true"),
                    new XElement(Ns + "ExecutionTimeLimit", "PT0S"),
                    new XElement(Ns + "Priority", "7")),
                new XElement(Ns + "Actions", new XAttribute("Context", "Author"),
                    new XElement(Ns + "Exec", new XElement(Ns + "Command", exePath)))));
        return doc.ToString();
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
        // Drain output so schtasks never blocks on a full pipe.
        _ = p.StandardOutput.ReadToEndAsync();
        _ = p.StandardError.ReadToEndAsync();
        if (p.WaitForExit(10_000)) return p.ExitCode;
        try { p.Kill(); } catch { }
        return -1;
    }
}
