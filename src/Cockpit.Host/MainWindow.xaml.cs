using System.IO;
﻿using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;

namespace Cockpit.Host;

public partial class MainWindow : Window
{
    private const string VirtualHost = "cockpit.local";
    private const string DevServerUrl = "http://localhost:5173";

    public MainWindow()
    {
        InitializeComponent();
    }

    public CoreWebView2? Core => Web.CoreWebView2;

    public async Task InitializeWebAsync(Action<string> onMessage)
    {
        var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cockpit", "WebView2");
        var env = await CoreWebView2Environment.CreateAsync(userDataFolder: dataDir);
        await Web.EnsureCoreWebView2Async(env);

        var core = Web.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
#if !DEBUG
        core.Settings.AreDevToolsEnabled = false;
#endif
        core.WebMessageReceived += (_, e) => onMessage(e.WebMessageAsJson);

        var uiDir = Path.Combine(AppContext.BaseDirectory, "ui");
        var devUrl = Environment.GetEnvironmentVariable("COCKPIT_DEV_URL");
#if DEBUG
        devUrl ??= Directory.Exists(uiDir) ? null : DevServerUrl;
#endif
        if (devUrl is not null)
        {
            core.Navigate(devUrl);
            return;
        }
        core.SetVirtualHostNameToFolderMapping(VirtualHost, uiDir, CoreWebView2HostResourceAccessKind.Deny);
        core.Navigate($"https://{VirtualHost}/index.html");
    }

    /// <summary>Lets the HTML title bar move the borderless window.</summary>
    public void BeginDrag()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        ReleaseCapture();
        SendMessage(hwnd, 0xA1 /* WM_NCLBUTTONDOWN */, (IntPtr)2 /* HTCAPTION */, IntPtr.Zero);
    }

    /// <summary>True when Windows hides the window without minimizing it (e.g. another virtual desktop).</summary>
    public bool IsCloaked()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        return hwnd != IntPtr.Zero && DwmGetWindowAttribute(hwnd, 14 /* DWMWA_CLOAKED */, out int cloaked, sizeof(int)) == 0 && cloaked != 0;
    }

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
}
