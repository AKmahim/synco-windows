using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;

namespace Synco.Core;

/// <summary>Base for connections with a background writer, so sending never blocks the UI thread.</summary>
public abstract class QueuedConnection : IClientConnection
{
    private readonly Channel<string> _outbox = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _cts = new();
    private int _closed;

    public abstract string Transport { get; }
    public abstract string RemoteAddress { get; }
    protected CancellationToken Token => _cts.Token;

    public void SendLine(string line)
    {
        if (_closed == 0) _outbox.Writer.TryWrite(line);
    }

    protected async Task RunWriterAsync(Func<string, CancellationToken, Task> write)
    {
        try
        {
            await foreach (var line in _outbox.Reader.ReadAllAsync(_cts.Token))
                await write(line, _cts.Token);
        }
        catch (Exception) { Close(); }
    }

    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        _outbox.Writer.TryComplete();
        _cts.Cancel();
        OnClose();
    }

    protected abstract void OnClose();
}

internal static class Net
{
    public static string Display(EndPoint? ep)
    {
        if (ep is not IPEndPoint ip) return ep?.ToString() ?? "?";
        var a = ip.Address.IsIPv4MappedToIPv6 ? ip.Address.MapToIPv4() : ip.Address;
        return a.ToString();
    }

    /// <summary>Listens on IPv6 + IPv4 where possible.</summary>
    public static TcpListener Listen(int port)
    {
        try
        {
            var l = new TcpListener(IPAddress.IPv6Any, port);
            l.Server.DualMode = true;
            l.Start();
            return l;
        }
        catch (SocketException)
        {
            var l = new TcpListener(IPAddress.Any, port);
            l.Start();
            return l;
        }
    }
}

// ================================================================================== TCP (Android, Wi-Fi)

/// <summary>Newline-delimited JSON over TCP on port 47390.</summary>
public sealed class TcpServer
{
    private readonly SyncoHost _host;
    private TcpListener? _listener;

    public TcpServer(SyncoHost host) => _host = host;

    public void Start(int port = Proto.TcpPort)
    {
        try
        {
            _listener = Net.Listen(port);
            _host.ReportStatus("Wi-Fi", $"Listening on port {port}");
            _ = AcceptLoop(_listener);
        }
        catch (Exception e)
        {
            _host.ReportStatus("Wi-Fi", $"Could not open port {port}: {e.Message}");
        }
    }

    private async Task AcceptLoop(TcpListener listener)
    {
        while (true)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(); }
            catch (Exception) { return; }
            client.NoDelay = true;
            _ = new TcpConnection(_host, client).RunAsync();
        }
    }

    private sealed class TcpConnection : QueuedConnection
    {
        private readonly SyncoHost _host;
        private readonly TcpClient _client;
        private readonly string _address;

        public TcpConnection(SyncoHost host, TcpClient client)
        {
            _host = host;
            _client = client;
            _address = Net.Display(client.Client.RemoteEndPoint);
        }

        public override string Transport => "Wi-Fi";
        public override string RemoteAddress => _address;

        public async Task RunAsync()
        {
            var session = _host.Open(this);
            var stream = _client.GetStream();
            _ = RunWriterAsync(async (line, ct) =>
            {
                var bytes = Encoding.UTF8.GetBytes(line + "\n");
                await stream.WriteAsync(bytes, ct);
            });
            var buffer = new LineBuffer();
            var chunk = new byte[64 * 1024];
            try
            {
                while (true)
                {
                    var n = await stream.ReadAsync(chunk, Token);
                    if (n == 0) break;
                    foreach (var line in buffer.Append(chunk.AsSpan(0, n))) _host.Deliver(session, line);
                }
            }
            catch (Exception) { /* disconnected */ }
            Close();
            _host.Closed(session);
        }

        protected override void OnClose()
        {
            try { _client.Close(); } catch (Exception) { }
        }
    }
}

// ================================================================================== Web app (iPhone / iPad)

/// <summary>
/// Serves the web app (static files) on 47391 and accepts its WebSocket on 47392.
/// Both ports run the same handler: a request with "Upgrade: websocket" becomes a session,
/// anything else is answered as a static-file GET.
/// </summary>
public sealed class WebServer
{
    private readonly SyncoHost _host;
    private readonly Func<string, byte[]?> _files;

    /// <param name="files">Returns the bytes for a path like "index.html" or "icons/icon-192.png", or null.</param>
    public WebServer(SyncoHost host, Func<string, byte[]?> files)
    {
        _host = host;
        _files = files;
    }

    public void Start(int httpPort = Proto.HttpPort, int wsPort = Proto.WsPort)
    {
        try
        {
            var http = Net.Listen(httpPort);
            var ws = Net.Listen(wsPort);
            _ = AcceptLoop(http);
            _ = AcceptLoop(ws);
            _host.ReportStatus("Web", $"Serving on port {httpPort}");
        }
        catch (Exception e)
        {
            _host.ReportStatus("Web", $"Could not open ports {httpPort}/{wsPort}: {e.Message}");
        }
    }

    private async Task AcceptLoop(TcpListener listener)
    {
        while (true)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(); }
            catch (Exception) { return; }
            client.NoDelay = true;
            _ = HandleAsync(client);
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        var stream = client.GetStream();
        try
        {
            var head = await ReadHeadAsync(stream);
            if (head == null) { client.Close(); return; }
            var lines = head.Split("\r\n");
            var parts = lines[0].Split(' ');
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var l in lines.Skip(1))
            {
                var i = l.IndexOf(':');
                if (i > 0) headers[l[..i].Trim()] = l[(i + 1)..].Trim();
            }

            if (headers.TryGetValue("Upgrade", out var up) && up.Equals("websocket", StringComparison.OrdinalIgnoreCase)
                && headers.TryGetValue("Sec-WebSocket-Key", out var key))
            {
                await AcceptWebSocket(client, stream, key);
                return;
            }

            await ServeFile(stream, parts.Length > 1 ? parts[0] : "", parts.Length > 1 ? parts[1] : "/");
        }
        catch (Exception) { /* client went away */ }
        client.Close();
    }

    private static async Task<string?> ReadHeadAsync(NetworkStream stream)
    {
        var buf = new List<byte>();
        var one = new byte[1024];
        while (buf.Count < 32 * 1024)
        {
            var n = await stream.ReadAsync(one);
            if (n == 0) return null;
            buf.AddRange(one.AsSpan(0, n).ToArray());
            var s = Encoding.ASCII.GetString(buf.ToArray());
            var end = s.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (end >= 0) return s[..end];
        }
        return null;
    }

    private async Task ServeFile(NetworkStream stream, string method, string target)
    {
        if (method != "GET" && method != "HEAD")
        {
            await Respond(stream, "405 Method Not Allowed", "text/plain", Array.Empty<byte>(), false);
            return;
        }
        var path = target.Split('?', '#')[0];
        path = Uri.UnescapeDataString(path).TrimStart('/');
        if (path.Length == 0 || path.EndsWith('/')) path += "index.html";
        // Only plain relative paths inside the web folder.
        byte[]? body = path.Contains("..") || path.Contains('\\') || path.Contains(':') ? null : _files(path);
        if (body == null)
        {
            await Respond(stream, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("Not found"), method == "HEAD");
            return;
        }
        await Respond(stream, "200 OK", ContentType(path), body, method == "HEAD");
    }

    private static async Task Respond(NetworkStream stream, string status, string type, byte[] body, bool headOnly)
    {
        var header = $"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\n" +
                     "Cache-Control: no-cache\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(header));
        if (!headOnly) await stream.WriteAsync(body);
        await stream.FlushAsync();
    }

    private static string ContentType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".html" => "text/html; charset=utf-8",
        ".js" => "text/javascript; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".webmanifest" or ".json" => "application/manifest+json",
        ".png" => "image/png",
        ".svg" => "image/svg+xml",
        ".ico" => "image/x-icon",
        _ => "application/octet-stream",
    };

    private async Task AcceptWebSocket(TcpClient client, NetworkStream stream, string key)
    {
        var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key.Trim() + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        var response = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" +
                       $"Sec-WebSocket-Accept: {accept}\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(response));

        var socket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions
        {
            IsServer = true,
            KeepAliveInterval = TimeSpan.FromSeconds(20),
        });
        var conn = new WebSocketConnection(_host, client, socket);
        await conn.RunAsync();
    }

    private sealed class WebSocketConnection : QueuedConnection
    {
        private readonly SyncoHost _host;
        private readonly TcpClient _client;
        private readonly WebSocket _socket;
        private readonly string _address;

        public WebSocketConnection(SyncoHost host, TcpClient client, WebSocket socket)
        {
            _host = host;
            _client = client;
            _socket = socket;
            _address = Net.Display(client.Client.RemoteEndPoint);
        }

        public override string Transport => "Web";
        public override string RemoteAddress => _address;

        public async Task RunAsync()
        {
            var session = _host.Open(this);
            _ = RunWriterAsync((line, ct) =>
                _socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(line)), WebSocketMessageType.Text, true, ct));

            var buffer = new byte[64 * 1024];
            var message = new MemoryStream();
            try
            {
                while (_socket.State == WebSocketState.Open)
                {
                    var r = await _socket.ReceiveAsync(buffer, Token);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    message.Write(buffer, 0, r.Count);
                    if (!r.EndOfMessage) continue;
                    var text = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                    message.SetLength(0);
                    foreach (var line in text.Split('\n'))
                        if (line.Length > 0) _host.Deliver(session, line);
                }
            }
            catch (Exception) { /* disconnected */ }
            Close();
            _host.Closed(session);
        }

        protected override void OnClose()
        {
            try { _socket.Abort(); } catch (Exception) { }
            try { _client.Close(); } catch (Exception) { }
        }
    }
}
