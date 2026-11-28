using System.Text.Json.Nodes;

namespace Synco.Core;

/// <summary>A transport-level connection (TCP socket, WebSocket or BLE central).</summary>
public interface IClientConnection
{
    string Transport { get; }
    string RemoteAddress { get; }
    /// <summary>Thread-safe; queues the line for sending.</summary>
    void SendLine(string line);
    void Close();
}

public sealed record ClientInfo(Guid Id, string Name, string Transport, string Address);

/// <summary>One connected phone: authentication + command dispatch. Dispatcher thread only.</summary>
public sealed class Session
{
    private readonly SyncoHost _host;
    public Guid Id { get; } = Guid.NewGuid();
    public IClientConnection Connection { get; }
    public bool Authenticated { get; private set; }
    public string DeviceName { get; private set; } = "Device";
    public DateTime ConnectedAt { get; } = DateTime.UtcNow;

    public Session(SyncoHost host, IClientConnection connection)
    {
        _host = host;
        Connection = connection;
    }

    public void Send(JsonObject message) => Connection.SendLine(message.ToJsonString());

    public void Receive(string line)
    {
        var msg = Json.Parse(line);
        if (msg == null) return;
        var type = msg.Str("t");

        if (!Authenticated)
        {
            switch (type)
            {
                case "hello": HandleHello(msg); break;
                case "ping": Send(new JsonObject { ["t"] = "pong" }); break;
                case "probe":
                    // Unauthenticated discovery, used by the phone's subnet scan.
                    Send(new JsonObject
                    {
                        ["t"] = "info", ["name"] = _host.Platform.ComputerName,
                        ["auth"] = _host.Settings.RequireAuth, ["os"] = _host.Platform.OsName,
                    });
                    break;
            }
            return;
        }
        _host.Handle(type, msg, this);
    }

    private void HandleHello(JsonObject msg)
    {
        var name = msg.Str("name").Trim();
        DeviceName = name.Length > 0 ? name : "Device";
        var settings = _host.Settings;
        if (settings.RequireAuth)
        {
            var code = new string(msg.Str("code").Where(char.IsDigit).ToArray());
            if (code != settings.ConnectionCode)
            {
                Send(new JsonObject { ["t"] = "auth", ["ok"] = false, ["reason"] = code.Length == 0 ? "required" : "wrong" });
                // Give the reply time to flush before dropping the link.
                _ = Task.Delay(500).ContinueWith(_ => Connection.Close());
                return;
            }
        }
        Authenticated = true;
        Send(new JsonObject
        {
            ["t"] = "welcome",
            ["name"] = _host.Platform.ComputerName,
            ["os"] = _host.Platform.OsName,
            ["v"] = Proto.Version,
            ["ax"] = _host.Platform.InputAllowed,
        });
        _host.SessionAuthenticated(this);
        _host.SendFocus(this);
    }
}

/// <summary>
/// Owns settings, the platform, sessions and the transports. Everything that touches
/// sessions or the platform runs on <see cref="Dispatcher"/>.
/// </summary>
public sealed class SyncoHost
{
    public Settings Settings { get; }
    public IPlatform Platform { get; }
    public IDispatcher Dispatcher { get; }

    private readonly Dictionary<Guid, Session> _sessions = new();
    private FocusInfo? _lastFocus;
    private Timer? _focusTimer;

    /// <summary>Raised (on the dispatcher) when the list of authenticated devices changes.</summary>
    public event Action<IReadOnlyList<ClientInfo>>? ClientsChanged;
    /// <summary>Raised (on the dispatcher) when a transport's status text changes: ("Wi-Fi", "Listening on …").</summary>
    public event Action<string, string>? StatusChanged;

    public IReadOnlyList<ClientInfo> Clients { get; private set; } = Array.Empty<ClientInfo>();

    public SyncoHost(Settings settings, IPlatform platform, IDispatcher dispatcher)
    {
        Settings = settings;
        Platform = platform;
        Dispatcher = dispatcher;
    }

    public void StartFocusWatcher()
    {
        _focusTimer = new Timer(_ => Dispatcher.Post(CheckFocus), null, 1000, 1000);
    }

    public void ReportStatus(string transport, string status) => Dispatcher.Post(() => StatusChanged?.Invoke(transport, status));

    // ---------------------------------------------------------------- sessions

    /// <summary>Creates a session for a new connection. Call from any thread.</summary>
    public Session Open(IClientConnection connection)
    {
        var session = new Session(this, connection);
        Dispatcher.Post(() => _sessions[session.Id] = session);
        return session;
    }

    /// <summary>Delivers a received line. Call from any thread.</summary>
    public void Deliver(Session session, string line) => Dispatcher.Post(() => session.Receive(line));

    /// <summary>Call from any thread when a connection ends.</summary>
    public void Closed(Session session) => Dispatcher.Post(() =>
    {
        if (!_sessions.Remove(session.Id)) return;
        PublishClients();
        Platform.ReleaseAllButtons();
    });

    internal void SessionAuthenticated(Session session)
    {
        Settings.RecentDevice = $"{session.DeviceName} ({session.Connection.RemoteAddress})";
        Settings.Save();
        PublishClients();
    }

    public void DisconnectAll()
    {
        foreach (var s in _sessions.Values.ToList()) s.Connection.Close();
    }

    private void PublishClients()
    {
        Clients = _sessions.Values.Where(s => s.Authenticated).OrderBy(s => s.ConnectedAt)
            .Select(s => new ClientInfo(s.Id, s.DeviceName, s.Connection.Transport, s.Connection.RemoteAddress))
            .ToList();
        ClientsChanged?.Invoke(Clients);
    }

    private void Broadcast(JsonObject message)
    {
        var line = message.ToJsonString();
        foreach (var s in _sessions.Values)
            if (s.Authenticated) s.Connection.SendLine(line);
    }

    // ---------------------------------------------------------------- focus (top bar on the phone)

    private JsonObject FocusMessage(FocusInfo? f) => new()
    {
        ["t"] = "focus",
        ["app"] = f?.App ?? "",
        ["title"] = f?.Title ?? "",
        ["icon"] = f?.IconBase64 ?? "",
        ["ax"] = Platform.InputAllowed,
    };

    internal void SendFocus(Session session)
    {
        _lastFocus = SafeFocus();
        session.Send(FocusMessage(_lastFocus));
    }

    private FocusInfo? SafeFocus()
    {
        try { return Platform.GetFocus(); }
        catch (Exception) { return null; }
    }

    private void CheckFocus()
    {
        if (!_sessions.Values.Any(s => s.Authenticated)) return;
        var now = SafeFocus();
        if (now == _lastFocus) return; // records compare by value
        _lastFocus = now;
        Broadcast(FocusMessage(now));
    }

    // ---------------------------------------------------------------- commands (see PROTOCOL.md)

    internal void Handle(string type, JsonObject msg, Session session)
    {
        var p = Platform;
        try
        {
            switch (type)
            {
                case "m": p.MoveMouse(msg.Num("x"), msg.Num("y")); break;
                case "b": p.MouseButton(msg.Str("b", "l"), msg.Str("a", "click"), msg.StrList("m"), msg.Int("n")); break;
                case "s": p.Scroll(msg.Num("x"), msg.Num("y")); break;
                case "txt": p.TypeText(msg.Str("s")); break;
                case "k": p.PressKey(msg.Str("k"), msg.StrList("m")); break;
                case "media": p.MediaKey(msg.Str("k")); break;
                case "sys": p.SystemAction(msg.Str("a")); break;
                case "url": p.OpenUrl(msg.Str("u")); break;
                case "open": p.OpenApp(msg.Str("id")); break;
                case "apps":
                    var apps = p.AppList();
                    apps["t"] = "apps";
                    session.Send(apps);
                    break;
                case "clip.set": p.SetClipboard(msg.Str("s")); break;
                case "clip.get": session.Send(new JsonObject { ["t"] = "clip", ["s"] = p.GetClipboard() }); break;
                case "focus": SendFocus(session); break;
                case "ping": session.Send(new JsonObject { ["t"] = "pong" }); break;
            }
        }
        catch (Exception e)
        {
            // A failing action must never take the server down.
            System.Diagnostics.Debug.WriteLine($"Synco: '{type}' failed: {e}");
        }
    }

    /// <summary>The page URL for iPhone / iPad (code included so the home-screen app connects by itself).</summary>
    public string WebAppUrl(string host, bool includeCode)
    {
        var url = $"http://{host}:{Proto.HttpPort}";
        return includeCode && Settings.RequireAuth ? $"{url}/?code={Settings.ConnectionCode}" : url;
    }

    /// <summary>Payload of the Android pairing QR code.</summary>
    public string PairingUrl(string ip)
    {
        var q = $"host={Uri.EscapeDataString(ip)}&port={Proto.TcpPort}&name={Uri.EscapeDataString(Platform.ComputerName)}";
        if (Settings.RequireAuth) q += $"&code={Settings.ConnectionCode}";
        return $"synco://connect?{q}";
    }
}
