using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Synco.Core;

// Usage: dotnet run --project Synco.DevHost -- [--tcp 47390] [--http 47391] [--ws 47392] [--web ../mac/Web] [--code 123456]
var opts = args.Select((a, i) => (a, i)).Where(x => x.a.StartsWith("--")).ToDictionary(x => x.a[2..], x => args.ElementAtOrDefault(x.i + 1) ?? "");
int Port(string k, int d) => opts.TryGetValue(k, out var v) && int.TryParse(v, out var p) ? p : d;

var webRoot = Path.GetFullPath(opts.GetValueOrDefault("web") ?? Path.Combine(AppContext.BaseDirectory, "../../../../../mac/Web"));
var settings = Settings.Load(Path.Combine(Path.GetTempPath(), "synco-devhost"));
if (opts.TryGetValue("code", out var code) && code.Length == 6) { settings.ConnectionCode = code; settings.Save(); }

var dispatcher = new LoopDispatcher();
var host = new SyncoHost(settings, new FakePlatform(), dispatcher);
host.StatusChanged += (t, s) => Console.WriteLine($"[{t}] {s}");
host.ClientsChanged += c => Console.WriteLine($"[clients] {string.Join(", ", c.Select(x => $"{x.Name} via {x.Transport} ({x.Address})"))}");

new TcpServer(host).Start(Port("tcp", Proto.TcpPort));
new WebServer(host, path =>
{
    var full = Path.GetFullPath(Path.Combine(webRoot, path));
    return full.StartsWith(webRoot + Path.DirectorySeparatorChar) && File.Exists(full) ? File.ReadAllBytes(full) : null;
}).Start(Port("http", Proto.HttpPort), Port("ws", Proto.WsPort));
host.StartFocusWatcher();

Console.WriteLine($"Synco DevHost · code {settings.ConnectionCode} · web root {webRoot}");
dispatcher.Run();

/// <summary>Single-threaded dispatcher, like the UI thread in the Windows app.</summary>
sealed class LoopDispatcher : IDispatcher
{
    private readonly BlockingCollection<Action> _queue = new();
    public void Post(Action action) => _queue.Add(action);
    public void Run() { foreach (var a in _queue.GetConsumingEnumerable()) a(); }
}

/// <summary>Logs every action instead of touching the OS.</summary>
sealed class FakePlatform : IPlatform
{
    private string _clipboard = "";
    private static void Log(string s) => Console.WriteLine($"  > {s}");
    public string ComputerName => "DevHost PC";
    public string OsName => "Windows";
    public bool InputAllowed => true;
    public void MoveMouse(double dx, double dy) => Log($"move {dx:0.##},{dy:0.##}");
    public void MouseButton(string b, string a, IReadOnlyCollection<string> m, int? n) => Log($"mouse {b} {a}{(m.Count > 0 ? " +" + string.Join("+", m) : "")}{(n is int c ? $" n={c}" : "")}");
    public void Scroll(double dx, double dy) => Log($"scroll {dx:0.##},{dy:0.##}");
    public void ReleaseAllButtons() { }
    public void TypeText(string t) => Log($"type \"{t}\"");
    public void PressKey(string k, IReadOnlyCollection<string> m) => Log($"key {(m.Count > 0 ? string.Join("+", m) + "+" : "")}{k}");
    public void MediaKey(string k) => Log($"media {k}");
    public void SystemAction(string a) => Log($"system {a}");
    public void OpenUrl(string u) => Log($"open url {u}");
    public void OpenApp(string id) => Log($"open app {id}");
    public JsonObject AppList() => new()
    {
        ["dock"] = new JsonArray(new JsonObject { ["id"] = "C:\\notepad.lnk", ["name"] = "Notepad", ["running"] = true, ["icon"] = "" }),
        ["other"] = new JsonArray(),
    };
    public FocusInfo? GetFocus() => new("Notepad", "Untitled - Notepad", "");
    public void SetClipboard(string s) { _clipboard = s; Log($"clipboard set \"{s}\""); }
    public string GetClipboard() => _clipboard;
}
