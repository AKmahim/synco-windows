using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using Synco.Windows.Platform;

namespace Synco.Windows.UI;

/// <summary>Synco palette (same as the Mac, Android and web apps).</summary>
internal static class Palette
{
    public static readonly Color Base = ColorTranslator.FromHtml("#161719");
    public static readonly Color Surface = ColorTranslator.FromHtml("#202225");
    public static readonly Color Raised = ColorTranslator.FromHtml("#27292D");
    public static readonly Color Pressed = ColorTranslator.FromHtml("#32353A");
    public static readonly Color Border = ColorTranslator.FromHtml("#34363A");
    public static readonly Color Text = ColorTranslator.FromHtml("#EDEEF0");
    public static readonly Color TextMuted = ColorTranslator.FromHtml("#9A9DA3");
    public static readonly Color Accent = ColorTranslator.FromHtml("#54C88A");
    public static readonly Color AccentPressed = ColorTranslator.FromHtml("#45B077");
    public static readonly Color OnAccent = ColorTranslator.FromHtml("#0F1A14");
    public static readonly Color Danger = ColorTranslator.FromHtml("#E5534B");

    // Segoe UI Variable is the native Windows 11 UI font; plain Segoe UI elsewhere.
    private static readonly string Family = FontFamily.Families.Any(f => f.Name == "Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
    public static Font UI(float size, FontStyle style = FontStyle.Regular) => new(Family, size, style, GraphicsUnit.Point);
    public static Font Mono(float size) => new("Consolas", size, FontStyle.Bold, GraphicsUnit.Point);

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>Dark title bar and rounded corners on Windows 10 20H1+ / 11.</summary>
    public static void DarkTitleBar(Form form)
    {
        try
        {
            var on = 1;
            Native.DwmSetWindowAttribute(form.Handle, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
            var round = 2; // DWMWCP_ROUND
            Native.DwmSetWindowAttribute(form.Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }
        catch (Exception) { }
    }
}

/// <summary>A card: Surface fill, 1 px Border, 10 px corners.</summary>
internal sealed class Card : Panel
{
    public Card()
    {
        DoubleBuffered = true;
        BackColor = Palette.Base;
        Padding = new Padding(16, 8, 16, 8);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Palette.Rounded(r, 10);
        using var fill = new SolidBrush(Palette.Surface);
        using var pen = new Pen(Palette.Border, 1);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }
}

/// <summary>1 px divider line.</summary>
internal sealed class Divider : Control
{
    public Divider()
    {
        Height = 1;
        Dock = DockStyle.Top;
        BackColor = Palette.Border;
    }
}

/// <summary>Accent-green switch.</summary>
[DefaultEvent(nameof(CheckedChanged))]
internal sealed class ToggleSwitch : Control
{
    private bool _checked;
    public event EventHandler? CheckedChanged;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        Size = new Size(40, 22);
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;
        TabStop = true;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Checked = !Checked;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter) Checked = !Checked;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var track = Palette.Rounded(r, r.Height / 2);
        using var fill = new SolidBrush(Checked ? Palette.Accent : Palette.Raised);
        g.FillPath(fill, track);
        if (!Checked)
        {
            using var pen = new Pen(Palette.Border, 1);
            g.DrawPath(pen, track);
        }
        var d = Height - 6f;
        var x = Checked ? Width - d - 3 : 3;
        using var knob = new SolidBrush(Checked ? Color.White : Palette.TextMuted);
        g.FillEllipse(knob, x, 3, d, d);
        if (Focused)
        {
            using var focus = new Pen(Palette.TextMuted, 1) { DashStyle = DashStyle.Dot };
            g.DrawPath(focus, track);
        }
    }
}

/// <summary>Flat 8 px-radius button. Primary = accent green; otherwise raised with a border.</summary>
internal sealed class FlatButton : Control
{
    private bool _hover, _down;
    public bool Primary { get; set; }
    public bool Danger { get; set; }

    public FlatButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;
        Font = Palette.UI(9.5f, FontStyle.Bold);
        Size = new Size(140, 34);
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter) OnClick(EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Palette.Rounded(r, 8);

        Color fill, fg;
        if (Primary)
        {
            fill = _down ? Palette.AccentPressed : Palette.Accent;
            fg = Palette.OnAccent;
        }
        else
        {
            fill = _down ? Palette.Pressed : _hover ? Palette.Pressed : Palette.Raised;
            fg = Danger ? Palette.Danger : Palette.Text;
        }
        if (!Enabled) { fill = Color.FromArgb(110, fill); fg = Color.FromArgb(110, fg); }

        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        if (!Primary)
        {
            using var pen = new Pen(Palette.Border, 1);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
