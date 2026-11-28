using System.Drawing;
using System.Net.NetworkInformation;
using System.Reflection;
using Synco.Core;
using Synco.Windows.Platform;
using Synco.Windows.UI;

namespace Synco.Windows;

/// <summary>Runs work on the WinForms UI thread.</summary>
internal sealed class UiDispatcher : IDispatcher
{
    private readonly SynchronizationContext _ctx;
    public UiDispatcher(SynchronizationContext ctx) => _ctx = ctx;
    public void Post(Action action) => _ctx.Post(_ => action(), null);
}

/// <summary>
/// The tray application: owns the server, the tray icon and the Preferences window.
/// Synco lives in the notification area (like the Mac menu-bar app).
/// </summary>
internal sealed class App : ApplicationContext
{
    public SyncoHost Host { get; }
    public DnsSdAdvertiser Dns { get; } = new();
    public string? Ip { get; private set; }
    /// <summary>Host for the iPhone link: "&lt;pc&gt;.local" when mDNS is registered, else the IP.</summary>
    public string WebHost => Dns.HostName ?? Ip ?? "localhost";
    /// <summary>Raised on the UI thread whenever anything shown in Preferences changes.</summary>
    public event Action? Changed;

    private readonly NotifyIcon _tray;
    private readonly BleServer _ble;
    private readonly Dictionary<string, string> _status = new() { ["Wi-Fi"] = "Starting…", ["Bluetooth"] = "Starting…", ["Web"] = "Starting…" };
    private readonly Control _uiAnchor = new();
    private PreferencesForm? _prefs;

    public static Icon AppIcon { get; } = LoadIcon();

    public App(bool startMinimized)
    {
        _uiAnchor.CreateControl(); // ensures a WindowsFormsSynchronizationContext on this thread
        var ctx = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        var settings = Settings.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Synco"));
        Host = new SyncoHost(settings, new WindowsPlatform(), new UiDispatcher(ctx));
        Host.StatusChanged += (t, s) => { _status[t] = s; Changed?.Invoke(); };
        Host.ClientsChanged += _ => { UpdateTray(); Changed?.Invoke(); };

        Ip = NetworkInfo.PrimaryIPv4();
        new TcpServer(Host).Start();
        new WebServer(Host, WebFile).Start();
        _ble = new BleServer(Host);
        _ = _ble.StartAsync(!settings.SilentMode);
        RegisterDns();
        Host.StartFocusWatcher();

        // Follow IP changes (new Wi-Fi, DHCP renewal): update the UI and the .local registration.
        NetworkChange.NetworkAddressChanged += (_, _) => Host.Dispatcher.Post(() =>
        {
            var ip = NetworkInfo.PrimaryIPv4();
            if (ip == Ip) return;
            Ip = ip;
            RegisterDns();
            Changed?.Invoke();
        });

        _tray = new NotifyIcon
        {
            Icon = AppIcon,
            Text = "Synco",
            Visible = true,
            ContextMenuStrip = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false },
        };
        _tray.DoubleClick += (_, _) => ShowPreferences();
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowPreferences(); };
        UpdateTray();

        if (!startMinimized) ShowPreferences();
    }

    public string StatusOf(string transport) => _status.TryGetValue(transport, out var s) ? s : "";

    public void SetSilentMode(bool silent)
    {
        Host.Settings.SilentMode = silent;
        Host.Settings.Save();
        _ble.SetAdvertising(!silent);
        RegisterDns();
        Changed?.Invoke();
    }

    private void RegisterDns()
    {
        if (Host.Settings.SilentMode) Dns.Unregister();
        else Dns.Register(Host.Platform.ComputerName, Ip);
    }

    public void ShowPreferences()
    {
        if (_prefs == null || _prefs.IsDisposed)
        {
            _prefs = new PreferencesForm(this);
            _prefs.FormClosed += (_, _) => _prefs = null;
        }
        _prefs.Show();
        if (_prefs.WindowState == FormWindowState.Minimized) _prefs.WindowState = FormWindowState.Normal;
        _prefs.Activate();
    }

    private void UpdateTray()
    {
        var menu = _tray.ContextMenuStrip!;
        menu.Items.Clear();
        menu.Items.Add(new ToolStripMenuItem($"{Host.Platform.ComputerName} — {Ip ?? "No network"}") { Enabled = false });
        menu.Items.Add(new ToolStripSeparator());
        if (Host.Clients.Count == 0)
        {
            menu.Items.Add(new ToolStripMenuItem("No devices connected") { Enabled = false });
        }
        else
        {
            foreach (var c in Host.Clients) menu.Items.Add(new ToolStripMenuItem($"{c.Name} · {c.Transport}") { Enabled = false });
            menu.Items.Add("Disconnect All", null, (_, _) => Host.DisconnectAll());
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Preferences…", null, (_, _) => ShowPreferences());
        menu.Items.Add("Quit Synco", null, (_, _) => Quit());
        _tray.Text = Host.Clients.Count == 0 ? "Synco" : $"Synco · {Host.Clients.Count} connected";
    }

    private void Quit()
    {
        _tray.Visible = false;
        Dns.Dispose();
        Host.DisconnectAll();
        ExitThread();
    }

    // ---------------------------------------------------------------- embedded web app

    private static readonly Dictionary<string, string> WebResources = Assembly.GetExecutingAssembly()
        .GetManifestResourceNames()
        .Where(n => n.StartsWith("web/") || n.StartsWith("web\\"))
        .ToDictionary(n => n[4..].Replace('\\', '/'), n => n, StringComparer.OrdinalIgnoreCase);

    private static byte[]? WebFile(string path)
    {
        if (!WebResources.TryGetValue(path.Replace('\\', '/'), out var name)) return null;
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (s == null) return null;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    // ---------------------------------------------------------------- icon

    private static Icon LoadIcon()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Synco.ico");
        return s != null ? new Icon(s) : SystemIcons.Application;
    }

    /// <summary>The logo mark (embedded Logo.png, 256 px); PictureBox scales it down to the requested size.</summary>
    public static Bitmap LogoBitmap(int size)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Logo.png");
        if (s != null) return new Bitmap(s);
        using var big = new Icon(AppIcon, new Size(Math.Max(size * 2, 128), Math.Max(size * 2, 128)));
        return big.ToBitmap();
    }

    /// <summary>Dark context menu to match the palette.</summary>
    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColors()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Palette.Text : Palette.TextMuted;
            base.OnRenderItemText(e);
        }

        private sealed class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Palette.Surface;
            public override Color MenuBorder => Palette.Border;
            public override Color MenuItemBorder => Palette.Raised;
            public override Color MenuItemSelected => Palette.Raised;
            public override Color MenuItemSelectedGradientBegin => Palette.Raised;
            public override Color MenuItemSelectedGradientEnd => Palette.Raised;
            public override Color SeparatorDark => Palette.Border;
            public override Color SeparatorLight => Palette.Border;
            public override Color ImageMarginGradientBegin => Palette.Surface;
            public override Color ImageMarginGradientMiddle => Palette.Surface;
            public override Color ImageMarginGradientEnd => Palette.Surface;
        }
    }
}
