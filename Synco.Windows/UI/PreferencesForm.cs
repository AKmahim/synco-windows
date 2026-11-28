using System.Drawing;
using System.Drawing.Drawing2D;
using Synco.Core;
using Synco.Windows.Platform;

namespace Synco.Windows.UI;

/// <summary>Preferences window, laid out like the Mac app's.</summary>
internal sealed class PreferencesForm : Form
{
    private const int InnerWidth = 460;   // card content width (96-dpi units)
    private readonly App _app;

    private readonly Label _status = new();
    private readonly Panel _statusDot = new();
    private readonly Label _nameIp = new();
    private readonly Label _recent = new();
    private readonly ToggleSwitch _startup = new();
    private readonly ToggleSwitch _auth = new();
    private readonly ToggleSwitch _silent = new();
    private readonly FlowLayoutPanel _digits = new();
    private readonly FlatButton _newCode = new() { Text = "New Code", Width = 110 };
    private readonly Label _wifi = new(), _bt = new(), _web = new(), _devices = new();

    public PreferencesForm(App app)
    {
        _app = app;
        Text = "Synco";
        Icon = App.AppIcon;
        BackColor = Palette.Base;
        ForeColor = Palette.Text;
        Font = Palette.UI(9.5f);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ShowInTaskbar = true;

        var root = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(24, 20, 24, 16),
            BackColor = Palette.Base,
        };
        Controls.Add(root);

        root.Controls.Add(Header());

        // ---------------------------------------------------------------- General
        root.Controls.Add(SectionLabel("General"));
        var showQr = new FlatButton { Text = "Show QR Code", Primary = true, Width = 130 };
        showQr.Click += (_, _) => new QrForm(_app, QrKind.Android).ShowDialog(this);
        var iphoneQr = new FlatButton { Text = "iPhone QR", Width = 110 };
        iphoneQr.Click += (_, _) => new QrForm(_app, QrKind.Web).ShowDialog(this);
        _startup.Checked = Startup.Enabled;
        _startup.CheckedChanged += (_, _) =>
        {
            try { Startup.Enabled = _startup.Checked; } catch (Exception) { }
        };
        root.Controls.Add(CardOf(
            Row(_nameIp, "This computer's name and IP", showQr),
            Row(Title("iPhone & iPad"), "No App Store app needed: scan with the Camera, then Add to Home Screen", iphoneQr),
            Row(Title("Recent Device"), "Most recently connected device", Muted(_recent)),
            Row(Title("Launch upon Startup"), "Start Synco when you sign in to Windows", _startup)));

        // ---------------------------------------------------------------- Security
        root.Controls.Add(SectionLabel("Security"));
        _auth.Checked = _app.Host.Settings.RequireAuth;
        _auth.CheckedChanged += (_, _) =>
        {
            _app.Host.Settings.RequireAuth = _auth.Checked;
            _app.Host.Settings.Save();
            Refresh_();
        };
        _silent.Checked = _app.Host.Settings.SilentMode;
        _silent.CheckedChanged += (_, _) => _app.SetSilentMode(_silent.Checked);
        _newCode.Click += (_, _) =>
        {
            _app.Host.Settings.ConnectionCode = Settings.NewCode();
            _app.Host.Settings.Save();
            Refresh_();
        };
        _digits.AutoSize = true;
        _digits.WrapContents = false;
        _digits.Margin = new Padding(0);
        var codeRow = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 8, 0, 8) };
        FixWidth(codeRow);
        codeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        codeRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var codeLeft = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        var codeTitle = Title("Connection Code");
        codeTitle.Margin = new Padding(0, 0, 0, 8);
        codeLeft.Controls.Add(codeTitle);
        codeLeft.Controls.Add(_digits);
        codeRow.Controls.Add(codeLeft, 0, 0);
        _newCode.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        codeRow.Controls.Add(_newCode, 1, 0);
        root.Controls.Add(CardOf(
            Row(Title("Require Authentication"), "Devices must enter a connection code before connecting", _auth),
            codeRow,
            Row(Title("Silent Mode"), "Don't broadcast presence; only answer devices that connect directly", _silent)));

        // ---------------------------------------------------------------- Status
        root.Controls.Add(SectionLabel("Status"));
        root.Controls.Add(CardOf(
            StatusRow("Wi-Fi", _wifi),
            StatusRow("Bluetooth", _bt),
            StatusRow("Web app", _web),
            StatusRow("Devices", _devices)));

        var version = new Label
        {
            Text = $"Synco {Application.ProductVersion.Split('+')[0]} for Windows",
            ForeColor = Palette.TextMuted,
            Font = Palette.UI(8.5f),
            AutoSize = false,
            Width = InnerWidth + 32,
            Height = 28,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, 8, 0, 0),
        };
        root.Controls.Add(version);

        Refresh_();
        _app.Changed += Refresh_;
        FormClosed += (_, _) => _app.Changed -= Refresh_;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Palette.DarkTitleBar(this);
    }

    /// <summary>Re-reads everything from the app state.</summary>
    private void Refresh_()
    {
        var s = _app.Host.Settings;
        _nameIp.Text = $"{_app.Host.Platform.ComputerName} ({_app.Ip ?? "No network"})";
        _recent.Text = s.RecentDevice;
        _auth.Checked = s.RequireAuth;

        _digits.SuspendLayout();
        _digits.Controls.Clear();
        foreach (var ch in s.ConnectionCode) _digits.Controls.Add(new DigitTile(ch, s.RequireAuth));
        _digits.ResumeLayout();
        _newCode.Enabled = s.RequireAuth;

        _wifi.Text = _app.StatusOf("Wi-Fi");
        _bt.Text = _app.StatusOf("Bluetooth");
        _web.Text = _app.StatusOf("Web");
        var clients = _app.Host.Clients;
        _devices.Text = clients.Count == 0 ? "None connected" : string.Join(", ", clients.Select(c => $"{c.Name} · {c.Transport}"));
        _devices.ForeColor = clients.Count == 0 ? Palette.TextMuted : Palette.Accent;
        _status.Text = clients.Count switch
        {
            0 => "Ready · waiting for devices",
            1 => "1 device connected",
            var n => $"{n} devices connected",
        };
        _status.ForeColor = clients.Count == 0 ? Palette.TextMuted : Palette.Accent;
        _statusDot.BackColor = clients.Count == 0 ? Palette.TextMuted : Palette.Accent;
    }

    // ---------------------------------------------------------------- building blocks

    private Control Header()
    {
        var p = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 0, 0, 16) };
        var logo = new PictureBox
        {
            Image = App.LogoBitmap(44),
            Size = new Size(44, 44),
            SizeMode = PictureBoxSizeMode.Zoom,
            Margin = new Padding(0, 0, 12, 0),
        };
        var right = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        right.Controls.Add(new Label { Text = "Synco", Font = Palette.UI(16, FontStyle.Bold), ForeColor = Palette.Text, AutoSize = true, Margin = new Padding(0) });
        var statusLine = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 0) };
        _statusDot.Size = new Size(8, 8);
        _statusDot.Margin = new Padding(0, 6, 6, 0);
        _statusDot.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Palette.Base);
            using var b = new SolidBrush(_statusDot.BackColor == Palette.Base ? Palette.TextMuted : _statusDot.BackColor);
            e.Graphics.FillEllipse(b, 0, 0, 7, 7);
        };
        _status.AutoSize = true;
        _status.Font = Palette.UI(9.5f, FontStyle.Bold);
        _status.Margin = new Padding(0);
        statusLine.Controls.Add(_statusDot);
        statusLine.Controls.Add(_status);
        right.Controls.Add(statusLine);
        p.Controls.Add(logo, 0, 0);
        p.Controls.Add(right, 1, 0);
        return p;
    }

    private static Label SectionLabel(string text) => new()
    {
        Text = text,
        ForeColor = Palette.TextMuted,
        Font = Palette.UI(9, FontStyle.Bold),
        AutoSize = true,
        Margin = new Padding(4, 4, 0, 8),
    };

    private static Label Title(string text) => new()
    {
        Text = text,
        Font = Palette.UI(9.75f, FontStyle.Bold),
        ForeColor = Palette.Text,
        AutoSize = true,
        Margin = new Padding(0),
    };

    private Label Muted(Label l)
    {
        l.ForeColor = Palette.TextMuted;
        l.AutoSize = true;
        l.MaximumSize = new Size(200, 0);
        l.Anchor = AnchorStyles.Right;
        l.Margin = new Padding(0);
        return l;
    }

    private static void FixWidth(Control c)
    {
        c.MinimumSize = new Size(InnerWidth, 0);
        c.MaximumSize = new Size(InnerWidth, 0);
    }

    private static Control Row(Label title, string subtitle, Control accessory)
    {
        title.Font = Palette.UI(9.75f, FontStyle.Bold);
        title.ForeColor = Palette.Text;
        title.AutoSize = true;
        title.Margin = new Padding(0);
        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 8, 0, 8) };
        FixWidth(t);
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var left = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 12, 0) };
        left.Controls.Add(title);
        left.Controls.Add(new Label
        {
            Text = subtitle,
            ForeColor = Palette.TextMuted,
            Font = Palette.UI(8.5f),
            AutoSize = true,
            MaximumSize = new Size(InnerWidth - 160, 0),
            Margin = new Padding(0, 2, 0, 0),
        });
        t.Controls.Add(left, 0, 0);
        accessory.Anchor = AnchorStyles.Right;
        if (accessory.Margin == Padding.Empty || accessory.Margin == new Padding(3)) accessory.Margin = new Padding(0);
        t.Controls.Add(accessory, 1, 0);
        return t;
    }

    private static Control StatusRow(string title, Label value)
    {
        value.ForeColor = Palette.TextMuted;
        value.Font = Palette.UI(9);
        value.AutoSize = true;
        value.MaximumSize = new Size(300, 0);
        value.TextAlign = ContentAlignment.MiddleRight;
        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 8, 0, 8) };
        FixWidth(t);
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        t.Controls.Add(Title(title), 0, 0);
        value.Anchor = AnchorStyles.Right;
        value.Margin = new Padding(0);
        t.Controls.Add(value, 1, 0);
        return t;
    }

    /// <summary>A card containing rows separated by 1 px dividers.</summary>
    private static Control CardOf(params Control[] rows)
    {
        var card = new Card { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 0, 16) };
        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Palette.Surface,
            Location = new Point(16, 4),
            Margin = new Padding(0),
        };
        for (var i = 0; i < rows.Length; i++)
        {
            if (i > 0) stack.Controls.Add(new Panel { BackColor = Palette.Border, Size = new Size(InnerWidth, 1), Margin = new Padding(0) });
            rows[i].BackColor = Palette.Surface;
            stack.Controls.Add(rows[i]);
        }
        card.Controls.Add(stack);
        card.Padding = new Padding(16, 4, 16, 4);
        return card;
    }

    /// <summary>One digit of the connection code in a 6 px-radius tile.</summary>
    private sealed class DigitTile : Control
    {
        private readonly char _digit;
        private readonly bool _active;

        public DigitTile(char digit, bool active)
        {
            _digit = digit;
            _active = active;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Size = new Size(32, 40);
            Margin = new Padding(0, 0, 8, 0);
            BackColor = Palette.Surface;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = Palette.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 6);
            using var fill = new SolidBrush(Palette.Raised);
            using var pen = new Pen(Palette.Border, 1);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
            using var font = Palette.Mono(15);
            TextRenderer.DrawText(g, _digit.ToString(), font, ClientRectangle,
                _active ? Palette.Text : Palette.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
