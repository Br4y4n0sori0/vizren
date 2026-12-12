using System.Xml.Linq;
using Cockpit.Infrastructure.Settings;

namespace Cockpit.Infrastructure.Tests;

public class StartupTaskTests
{
    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    private static XDocument Xml() => XDocument.Parse(ScheduledTaskStartup.BuildTaskXml(@"C:\Apps\Cockpit & Co\Cockpit.Host.exe", @"PC\wuach"));

    [Fact]
    public void TaskXml_HasNoTimeLimit()
    {
        Assert.Equal("PT0S", Xml().Descendants(Ns + "ExecutionTimeLimit").Single().Value);
    }

    [Fact]
    public void TaskXml_RunsOnBattery()
    {
        var doc = Xml();
        Assert.Equal("false", doc.Descendants(Ns + "DisallowStartIfOnBatteries").Single().Value);
        Assert.Equal("false", doc.Descendants(Ns + "StopIfGoingOnBatteries").Single().Value);
    }

    [Fact]
    public void TaskXml_LogonTriggerHighestPrivilegesAndEscapedPath()
    {
        var doc = Xml();
        Assert.Equal(@"PC\wuach", doc.Descendants(Ns + "LogonTrigger").Single().Element(Ns + "UserId")!.Value);
        Assert.Equal("HighestAvailable", doc.Descendants(Ns + "RunLevel").Single().Value);
        Assert.Equal("InteractiveToken", doc.Descendants(Ns + "LogonType").Single().Value);
        Assert.Equal(@"C:\Apps\Cockpit & Co\Cockpit.Host.exe", doc.Descendants(Ns + "Command").Single().Value);
    }
}
