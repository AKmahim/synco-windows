using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Channels;
using Synco.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

namespace Synco.Windows.Platform;

/// <summary>
/// Bluetooth transport: the PC acts as a BLE peripheral with the same GATT service as the Mac app.
/// The phone writes newline-delimited JSON to RX and receives replies as notifications on TX.
/// Needs a Bluetooth adapter that supports the peripheral role (most built-in Windows 10/11 adapters do).
/// </summary>
internal sealed class BleServer
{
    private readonly SyncoHost _host;
    private GattServiceProvider? _provider;
    private GattLocalCharacteristic? _tx;
    private readonly Dictionary<string, BleClient> _clients = new();
    private readonly object _lock = new();

    public BleServer(SyncoHost host) => _host = host;

    public async Task StartAsync(bool advertise)
    {
        try
        {
            var adapter = await BluetoothAdapter.GetDefaultAsync();
            if (adapter == null) { _host.ReportStatus("Bluetooth", "No Bluetooth adapter"); return; }
            if (!adapter.IsPeripheralRoleSupported) { _host.ReportStatus("Bluetooth", "This adapter can't act as a peripheral"); return; }

            var result = await GattServiceProvider.CreateAsync(Proto.BleService);
            if (result.Error != BluetoothError.Success) { _host.ReportStatus("Bluetooth", $"Unavailable ({result.Error})"); return; }
            _provider = result.ServiceProvider;

            var rxResult = await _provider.Service.CreateCharacteristicAsync(Proto.BleRx, new GattLocalCharacteristicParameters
            {
                CharacteristicProperties = GattCharacteristicProperties.Write | GattCharacteristicProperties.WriteWithoutResponse,
                WriteProtectionLevel = GattProtectionLevel.Plain,
            });
            var txResult = await _provider.Service.CreateCharacteristicAsync(Proto.BleTx, new GattLocalCharacteristicParameters
            {
                CharacteristicProperties = GattCharacteristicProperties.Notify,
                ReadProtectionLevel = GattProtectionLevel.Plain,
            });
            if (rxResult.Error != BluetoothError.Success || txResult.Error != BluetoothError.Success)
            {
                _host.ReportStatus("Bluetooth", "Could not create the Synco service");
                return;
            }
            rxResult.Characteristic.WriteRequested += OnWriteRequested;
            _tx = txResult.Characteristic;
            _tx.SubscribedClientsChanged += OnSubscribedClientsChanged;
            _provider.AdvertisementStatusChanged += (_, e) =>
                _host.ReportStatus("Bluetooth", e.Status == GattServiceProviderAdvertisementStatus.Started ? "On (advertising)" : $"On ({e.Status})");
            SetAdvertising(advertise);
        }
        catch (Exception e)
        {
            _host.ReportStatus("Bluetooth", $"Unavailable: {e.Message}");
        }
    }

    /// <summary>Silent Mode stops advertising; already-paired phones can still connect.</summary>
    public void SetAdvertising(bool on)
    {
        if (_provider == null) return;
        try
        {
            if (_provider.AdvertisementStatus is GattServiceProviderAdvertisementStatus.Started or GattServiceProviderAdvertisementStatus.StartedWithoutAllAdvertisementData)
                _provider.StopAdvertising();
            _provider.StartAdvertising(new GattServiceProviderAdvertisingParameters { IsConnectable = true, IsDiscoverable = on });
            if (!on) _host.ReportStatus("Bluetooth", "On (silent)");
        }
        catch (Exception e)
        {
            _host.ReportStatus("Bluetooth", $"Advertising failed: {e.Message}");
        }
    }

    private async void OnWriteRequested(GattLocalCharacteristic sender, GattWriteRequestedEventArgs args)
    {
        using var deferral = args.GetDeferral();
        try
        {
            var request = await args.GetRequestAsync();
            if (request == null) return;
            var bytes = request.Value.ToArray();
            ClientFor(args.Session).Received(bytes);
            if (request.Option == GattWriteOption.WriteWithResponse) request.Respond();
        }
        catch (Exception) { /* client went away */ }
        finally { deferral.Complete(); }
    }

    private void OnSubscribedClientsChanged(GattLocalCharacteristic sender, object args)
    {
        var subscribed = sender.SubscribedClients.ToList();
        lock (_lock)
        {
            foreach (var c in subscribed)
            {
                var client = ClientFor(c.Session);
                client.Subscriber = c;
            }
            // A client that unsubscribed has disconnected.
            var live = subscribed.Select(c => c.Session.DeviceId.Id).ToHashSet();
            foreach (var gone in _clients.Keys.Where(k => !live.Contains(k)).ToList())
                _clients[gone].Close();
        }
    }

    private BleClient ClientFor(GattSession session)
    {
        lock (_lock)
        {
            var id = session.DeviceId.Id;
            if (_clients.TryGetValue(id, out var existing)) return existing;
            var client = new BleClient(this, id);
            _clients[id] = client;
            client.Start();
            return client;
        }
    }

    private void Remove(string id)
    {
        lock (_lock) _clients.Remove(id);
    }

    private sealed class BleClient : QueuedConnection
    {
        private readonly BleServer _server;
        private readonly string _id;
        private readonly LineBuffer _buffer = new();
        private Session? _session;
        public GattSubscribedClient? Subscriber { get; set; }

        public BleClient(BleServer server, string id)
        {
            _server = server;
            _id = id;
        }

        public override string Transport => "Bluetooth";
        public override string RemoteAddress => "BLE " + _id[Math.Max(0, _id.Length - 8)..];

        public void Start()
        {
            _session = _server._host.Open(this);
            _ = RunWriterAsync(async (line, _) =>
            {
                var tx = _server._tx;
                var sub = Subscriber;
                if (tx == null || sub == null) return;
                var data = System.Text.Encoding.UTF8.GetBytes(line + "\n");
                var chunk = Math.Max(20, (int)sub.MaxNotificationSize);
                for (var o = 0; o < data.Length; o += chunk)
                {
                    var piece = data.AsSpan(o, Math.Min(chunk, data.Length - o)).ToArray();
                    await tx.NotifyValueAsync(piece.AsBuffer(), sub);
                }
            });
        }

        public void Received(byte[] bytes)
        {
            if (_session == null) return;
            foreach (var line in _buffer.Append(bytes)) _server._host.Deliver(_session, line);
        }

        protected override void OnClose()
        {
            if (_session != null) _server._host.Closed(_session);
            _session = null;
            _server.Remove(_id);
        }
    }
}
