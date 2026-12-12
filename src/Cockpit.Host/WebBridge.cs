using System.Text.Json;
using System.Windows.Threading;
using Cockpit.Application;
using Cockpit.Application.Ports;
using Cockpit.Infrastructure.Settings;
using Microsoft.Web.WebView2.Core;

namespace Cockpit.Host;

/// <summary>
/// JSON messages between host and UI.
/// Host → UI: frame, settings, monitors. UI → host: ready, saveSettings, window, openPawnIoPage.
/// </summary>
public sealed class WebBridge(Dispatcher dispatcher, Func<CoreWebView2?> web) : IUiSink
{
    private int _pending;

    public event Action? Ready;
    public event Action<Settings>? SaveSettings;
    public event Action<string>? WindowCommand;
    public event Action? OpenPawnIoPage;

    /// <summary>Called from the sampling thread. Drops a frame if the previous one is still queued.</summary>
    public void Publish(UiFrame frame)
    {
        if (Interlocked.Exchange(ref _pending, 1) == 1) return;
        var json = Envelope("frame", frame);
        dispatcher.InvokeAsync(() =>
        {
            Interlocked.Exchange(ref _pending, 0);
            web()?.PostWebMessageAsJson(json);
        }, DispatcherPriority.Background);
    }

    public void Send<T>(string type, T data) => web()?.PostWebMessageAsJson(Envelope(type, data));

    public void OnMessage(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var type = root.GetProperty("type").GetString();
            root.TryGetProperty("data", out var data);
            switch (type)
            {
                case "ready": Ready?.Invoke(); break;
                case "saveSettings":
                    if (data.Deserialize<Settings>(CockpitJson.Options) is { } s) SaveSettings?.Invoke(s);
                    break;
                case "window": WindowCommand?.Invoke(data.GetString() ?? ""); break;
                case "openPawnIoPage": OpenPawnIoPage?.Invoke(); break;
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // Malformed message from the page: ignore.
        }
    }

    private static string Envelope<T>(string type, T data) =>
        JsonSerializer.Serialize(new { type, data }, CockpitJson.Options);
}
