using Forms = System.Windows.Forms;

namespace Cockpit.Host;

/// <summary>Notification-area icon: Show, Always on top, Exit.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _topMost;

    public TrayIcon(Action show, Action<bool> setTopMost, Action exit, bool topMost)
    {
        _topMost = new Forms.ToolStripMenuItem("Always on top") { Checked = topMost, CheckOnClick = true };
        _topMost.CheckedChanged += (_, _) => setTopMost(_topMost.Checked);

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Show", null, (_, _) => show());
        menu.Items.Add(_topMost);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => exit());

        _icon = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application,
            Text = "Cockpit",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => show();
    }

    public void SetTopMost(bool on) => _topMost.Checked = on;

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
