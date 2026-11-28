using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Synco.Core;

namespace Synco.Windows.Platform;

internal static class NetworkInfo
{
    /// <summary>IPv4 of the active Wi-Fi / Ethernet adapter (one with a default gateway).</summary>
    public static string? PrimaryIPv4()
    {
        var candidates = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                        && n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet
                            or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT
                        && !n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
                        && !n.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase))
            .Select(n => (n, p: n.GetIPProperties()))
            .OrderByDescending(x => x.p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
            .ThenByDescending(x => x.n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
        foreach (var (_, props) in candidates)
        {
            var addr = props.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork
                                                                  && !IPAddress.IsLoopback(a.Address));
            if (addr != null) return addr.Address.ToString();
        }
        return null;
    }

    /// <summary>DNS-safe host label, e.g. "Mahims-Laptop" (used as "Mahims-Laptop.local").</summary>
    public static string HostLabel(string computerName)
    {
        var s = Regex.Replace(computerName, "[^A-Za-z0-9-]+", "-").Trim('-');
        return s.Length == 0 ? "synco-pc" : s[..Math.Min(s.Length, 63)];
    }
}

/// <summary>"Launch upon Startup" via HKCU\…\Run.</summary>
internal static class Startup
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Synco";

    public static bool Enabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(Key);
            return k?.GetValue(Name) is string;
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            if (value) k.SetValue(Name, $"\"{Environment.ProcessPath}\" --minimized");
            else k.DeleteValue(Name, false);
        }
    }
}

/// <summary>
/// Advertises "_synco._tcp" and the host name "&lt;pc&gt;.local" over multicast DNS with the
/// built-in Windows DNS-SD API (Windows 10 1809+). Android finds the PC by the service; the
/// iPhone web app uses the .local name so it keeps working when the PC's IP changes.
/// </summary>
internal sealed class DnsSdAdvertiser : IDisposable
{
    private const int DNS_QUERY_REQUEST_VERSION1 = 1;
    private const int DNS_REQUEST_PENDING = 9506;

    [StructLayout(LayoutKind.Sequential)]
    private struct DNS_SERVICE_REGISTER_REQUEST
    {
        public uint Version;
        public uint InterfaceIndex;
        public IntPtr pServiceInstance;
        public IntPtr pRegisterCompletionCallback;
        public IntPtr pQueryContext;
        public IntPtr hCredentials;
        public int unicastEnabled;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void RegisterComplete(uint status, IntPtr context, IntPtr instance);

    [DllImport("dnsapi.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DnsServiceConstructInstance(string serviceName, string hostName, IntPtr ip4, IntPtr ip6,
        ushort port, ushort priority, ushort weight, uint propertiesCount, string[]? keys, string[]? values);
    [DllImport("dnsapi.dll")] private static extern uint DnsServiceRegister(ref DNS_SERVICE_REGISTER_REQUEST request, IntPtr cancel);
    [DllImport("dnsapi.dll")] private static extern uint DnsServiceDeRegister(ref DNS_SERVICE_REGISTER_REQUEST request, IntPtr cancel);

    // Kept in a static field so the GC never collects the delegate Windows calls back into.
    // The instance memory is intentionally not freed here: the docs don't say whether the callback's
    // pointer is our own instance, and a few hundred bytes per network change isn't worth a double free.
    private static readonly RegisterComplete Callback = (_, _, _) => { };

    private DNS_SERVICE_REGISTER_REQUEST _request;
    private IntPtr _instance;
    private IntPtr _ip4;
    private bool _registered;

    /// <summary>"Mahims-Laptop.local" once registered, otherwise null.</summary>
    public string? HostName { get; private set; }

    public bool Register(string computerName, string? ipv4)
    {
        Unregister();
        if (ipv4 == null || !IPAddress.TryParse(ipv4, out var ip)) return false;
        try
        {
            var label = NetworkInfo.HostLabel(computerName);
            var host = label + ".local";
            _ip4 = Marshal.AllocHGlobal(4);
            Marshal.WriteInt32(_ip4, BitConverter.ToInt32(ip.GetAddressBytes(), 0)); // IP4_ADDRESS, network order
            var service = $"{computerName}.{Proto.BonjourType}.local";
            _instance = DnsServiceConstructInstance(service, host, _ip4, IntPtr.Zero, (ushort)Proto.TcpPort, 0, 0, 0, null, null);
            if (_instance == IntPtr.Zero) return false;
            _request = new DNS_SERVICE_REGISTER_REQUEST
            {
                Version = DNS_QUERY_REQUEST_VERSION1,
                pServiceInstance = _instance,
                pRegisterCompletionCallback = Marshal.GetFunctionPointerForDelegate(Callback),
            };
            var status = DnsServiceRegister(ref _request, IntPtr.Zero);
            _registered = status == DNS_REQUEST_PENDING;
            HostName = _registered ? host : null;
            return _registered;
        }
        catch (Exception)
        {
            // dnsapi.dll without DNS-SD (Windows older than 10 1809): discovery falls back to the
            // phone's subnet scan, and the iPhone link uses the IP address.
            HostName = null;
            return false;
        }
    }

    public void Unregister()
    {
        if (_registered)
        {
            try { DnsServiceDeRegister(ref _request, IntPtr.Zero); } catch (Exception) { }
            _registered = false;
        }
        _ip4 = IntPtr.Zero; // owned by the (possibly still referenced) registration; see Callback
        _instance = IntPtr.Zero;
        HostName = null;
    }

    public void Dispose() => Unregister();
}
