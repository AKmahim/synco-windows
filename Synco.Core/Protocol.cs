using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Synco.Core;

/// <summary>Shared constants. Keep in sync with the Mac (Protocol.swift) and Android (Protocol.kt) apps.</summary>
public static class Proto
{
    public const int Version = 1;
    public const int TcpPort = 47390;
    public const int HttpPort = 47391;
    public const int WsPort = 47392;
    public const string BonjourType = "_synco._tcp";

    public static readonly Guid BleService = Guid.Parse("2B3E2D41-2E29-4FA6-9B31-59648166BDFE");
    /// <summary>Phone → computer (write / write without response).</summary>
    public static readonly Guid BleRx = Guid.Parse("66B2FD2F-AAAA-430F-8598-598ACD49F3BE");
    /// <summary>Computer → phone (notify).</summary>
    public static readonly Guid BleTx = Guid.Parse("14415C49-D0BA-4D53-93AA-D307E6836323");
}

/// <summary>Splits a byte stream into newline-delimited UTF-8 lines.</summary>
public sealed class LineBuffer
{
    private readonly List<byte> _data = new();

    public List<string> Append(ReadOnlySpan<byte> chunk)
    {
        var lines = new List<string>();
        foreach (var b in chunk)
        {
            if (b == (byte)'\n')
            {
                if (_data.Count > 0) lines.Add(Encoding.UTF8.GetString(_data.ToArray()));
                _data.Clear();
            }
            else
            {
                _data.Add(b);
            }
        }
        if (_data.Count > 1_000_000) _data.Clear(); // a client that never sends '\n'
        return lines;
    }
}

public static class Json
{
    public static JsonObject? Parse(string line)
    {
        try { return JsonNode.Parse(line) as JsonObject; }
        catch (JsonException) { return null; }
    }

    public static string Str(this JsonObject o, string key, string fallback = "") =>
        o.TryGetPropertyValue(key, out var n) && n is JsonValue v && v.TryGetValue<string>(out var s) ? s : fallback;

    public static double Num(this JsonObject o, string key)
    {
        if (!o.TryGetPropertyValue(key, out var n) || n is not JsonValue v) return 0;
        if (v.TryGetValue<double>(out var d)) return d;
        if (v.TryGetValue<int>(out var i)) return i;
        if (v.TryGetValue<long>(out var l)) return l;
        return 0;
    }

    public static int? Int(this JsonObject o, string key) =>
        o.TryGetPropertyValue(key, out var n) && n is JsonValue v && v.TryGetValue<int>(out var i) ? i : null;

    public static List<string> StrList(this JsonObject o, string key)
    {
        var list = new List<string>();
        if (o.TryGetPropertyValue(key, out var n) && n is JsonArray arr)
            foreach (var item in arr)
                if (item is JsonValue v && v.TryGetValue<string>(out var s)) list.Add(s.ToLowerInvariant());
        return list;
    }
}
