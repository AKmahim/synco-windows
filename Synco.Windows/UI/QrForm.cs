using System.Drawing;
using QRCoder;

namespace Synco.Windows.UI;

internal enum QrKind { Android, Web }

/// <summary>Pairing QR code: Android app (synco://…) or the iPhone web app (http://…).</summary>
internal sealed class QrForm : Form
{
    public QrForm(App app, QrKind kind)
    {
        Text = kind == QrKind.Web ? "Open Synco on your iPhone" : "Pair your phone";
        Icon = App.AppIcon;
        BackColor = Palette.Base;
        ForeColor = Palette.Text;
        Font = Palette.UI(9.5f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var host = app.WebHost;
        var payload = kind == QrKind.Web ? app.Host.WebAppUrl(host, includeCode: true) : app.Host.PairingUrl(app.Ip ?? "");

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Padding = new Padding(28, 24, 28, 24),
            BackColor = Palette.Base,
        };
        Controls.Add(stack);

        stack.Controls.Add(Centered(new Label
        {
            Text = kind == QrKind.Web ? "Open Synco on your iPhone" : "Scan with Synco on your phone",
            Font = Palette.UI(12, FontStyle.Bold),
            ForeColor = Palette.Text,
            AutoSize = true,
        }));

        var qr = new PictureBox
        {
            Size = new Size(252, 252),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.White,
            Padding = new Padding(16),
            Margin = new Padding(0, 16, 0, 12),
            Image = Render(payload),
        };
        stack.Controls.Add(qr);

        if (kind == QrKind.Web)
        {
            stack.Controls.Add(Centered(new Label
            {
                Text = app.Host.WebAppUrl(host, includeCode: false),
                Font = Palette.Mono(10),
                ForeColor = Palette.Text,
                AutoSize = true,
            }));
            if (app.Dns.HostName != null)
            {
                stack.Controls.Add(Centered(new Label
                {
                    Text = $"This name stays the same when the PC's IP changes.\nIf it doesn't load, use {app.Host.WebAppUrl(app.Ip ?? "", false)}",
                    Font = Palette.UI(8.5f),
                    ForeColor = Palette.TextMuted,
                    AutoSize = true,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Margin = new Padding(0, 4, 0, 0),
                }));
            }
        }

        stack.Controls.Add(Centered(new Label
        {
            Text = kind == QrKind.Web
                ? "Point the iPhone Camera at this code and open the link in Safari.\nThen tap Share → Add to Home Screen to install Synco.\nBoth devices must be on the same Wi-Fi network."
                : "Tap + on the phone's connect screen, then choose Scan QR Code.\nBoth devices must be on the same Wi-Fi network.",
            Font = Palette.UI(8.5f),
            ForeColor = Palette.TextMuted,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, 12, 0, 16),
        }));

        var done = new FlatButton { Text = "Done", Primary = true, Width = 100 };
        done.Click += (_, _) => Close();
        stack.Controls.Add(Centered(done));
        AcceptButton = null;
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode is Keys.Escape or Keys.Enter) Close(); };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Palette.DarkTitleBar(this);
    }

    private static Control Centered(Control c)
    {
        c.Anchor = AnchorStyles.None;
        if (c.Margin == new Padding(3)) c.Margin = new Padding(0);
        return c;
    }

    private static Image Render(string text)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(10);
        using var ms = new MemoryStream(png);
        return new Bitmap(Image.FromStream(ms));
    }
}
