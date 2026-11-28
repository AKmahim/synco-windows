using System.Runtime.InteropServices;
using static Synco.Windows.Platform.Native;

namespace Synco.Windows.Platform;

/// <summary>
/// Mouse and keyboard injection with SendInput.
///
/// The phone apps speak "Mac" (Cmd, Option, Mac shortcuts like Cmd+[ for Back), so this class
/// translates: Cmd → Ctrl, Option → Alt, plus a table of Mac shortcuts that differ on Windows.
/// A phone that knows it's talking to Windows can also send "win" and "alt" directly.
/// </summary>
internal sealed class WindowsInput
{
    private readonly HashSet<string> _pressed = new();
    private double _remX, _remY, _scrollRemX, _scrollRemY;

    // ------------------------------------------------------------------ mouse

    public void MoveMouse(double dx, double dy)
    {
        GetCursorPos(out var p);
        // Phones send movement in "points"; scale to physical pixels on high-DPI screens.
        var scale = MonitorScale(p);
        _remX += dx * scale;
        _remY += dy * scale;
        var ix = (int)Math.Truncate(_remX);
        var iy = (int)Math.Truncate(_remY);
        _remX -= ix;
        _remY -= iy;
        if (ix == 0 && iy == 0) return;

        var target = Clamp(new POINT { X = p.X + ix, Y = p.Y + iy }, p);

        // Absolute positioning over the virtual desktop: unaffected by "Enhance pointer precision".
        int vx = GetSystemMetrics(SM_XVIRTUALSCREEN), vy = GetSystemMetrics(SM_YVIRTUALSCREEN);
        int vw = Math.Max(1, GetSystemMetrics(SM_CXVIRTUALSCREEN) - 1), vh = Math.Max(1, GetSystemMetrics(SM_CYVIRTUALSCREEN) - 1);
        var input = Mouse(MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK,
            (int)Math.Round((target.X - vx) * 65535.0 / vw), (int)Math.Round((target.Y - vy) * 65535.0 / vh));
        Send(input);
    }

    private static double MonitorScale(POINT p)
    {
        try
        {
            var mon = MonitorFromPoint(p, MONITOR_DEFAULTTONEAREST);
            if (GetDpiForMonitor(mon, 0, out var dpi, out _) == 0 && dpi > 0) return dpi / 96.0;
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        return 1.0;
    }

    /// <summary>Keeps the cursor on a monitor, sliding along edges like a real mouse.</summary>
    private static POINT Clamp(POINT target, POINT current)
    {
        if (MonitorFromPoint(target, MONITOR_DEFAULTTONULL) != IntPtr.Zero) return target;
        var slideX = new POINT { X = target.X, Y = current.Y };
        if (MonitorFromPoint(slideX, MONITOR_DEFAULTTONULL) != IntPtr.Zero) return slideX;
        var slideY = new POINT { X = current.X, Y = target.Y };
        if (MonitorFromPoint(slideY, MONITOR_DEFAULTTONULL) != IntPtr.Zero) return slideY;
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(current.X, current.Y)).Bounds;
        return new POINT
        {
            X = Math.Clamp(target.X, screen.Left, screen.Right - 1),
            Y = Math.Clamp(target.Y, screen.Top, screen.Bottom - 1),
        };
    }

    public void MouseButton(string button, string action, IReadOnlyCollection<string> mods)
    {
        var (down, up) = button switch
        {
            "r" => (MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP),
            "m" => (MOUSEEVENTF_MIDDLEDOWN, MOUSEEVENTF_MIDDLEUP),
            _ => (MOUSEEVENTF_LEFTDOWN, MOUSEEVENTF_LEFTUP),
        };
        var modKeys = ModifierKeys(mods);
        PressModifiers(modKeys, true);
        switch (action)
        {
            case "down":
                _pressed.Add(button);
                Send(Mouse(down));
                break;
            case "up":
                _pressed.Remove(button);
                Send(Mouse(up));
                break;
            case "dbl":
                Send(Mouse(down), Mouse(up), Mouse(down), Mouse(up));
                break;
            default:
                Send(Mouse(down), Mouse(up));
                break;
        }
        PressModifiers(modKeys, false);
    }

    public void ReleaseAllButtons()
    {
        foreach (var b in _pressed.ToList()) MouseButton(b, "up", Array.Empty<string>());
        _pressed.Clear();
    }

    /// <summary>Pixels from the phone. Positive y = scroll towards the top of the document.</summary>
    public void Scroll(double dx, double dy)
    {
        // One wheel notch (120) scrolls ~3 lines (~60 px), so ~2 units per pixel.
        _scrollRemY += dy * 2;
        _scrollRemX += -dx * 2; // Windows: positive horizontal wheel scrolls right
        var iy = (int)Math.Truncate(_scrollRemY);
        var ix = (int)Math.Truncate(_scrollRemX);
        _scrollRemY -= iy;
        _scrollRemX -= ix;
        if (iy != 0) Send(Mouse(MOUSEEVENTF_WHEEL, data: unchecked((uint)iy)));
        if (ix != 0) Send(Mouse(MOUSEEVENTF_HWHEEL, data: unchecked((uint)ix)));
    }

    // ------------------------------------------------------------------ keyboard

    private static readonly Dictionary<string, ushort> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["return"] = 0x0D, ["enter"] = 0x0D, ["tab"] = 0x09, ["space"] = 0x20,
        ["backspace"] = 0x08, ["delete"] = 0x2E, ["forwarddelete"] = 0x2E,
        ["escape"] = 0x1B, ["esc"] = 0x1B,
        ["left"] = 0x25, ["up"] = 0x26, ["right"] = 0x27, ["down"] = 0x28,
        ["home"] = 0x24, ["end"] = 0x23, ["pageup"] = 0x21, ["pagedown"] = 0x22,
        ["insert"] = 0x2D, ["help"] = 0x2F, ["capslock"] = 0x14,
        ["kp0"] = 0x60, ["kp1"] = 0x61, ["kp2"] = 0x62, ["kp3"] = 0x63, ["kp4"] = 0x64,
        ["kp5"] = 0x65, ["kp6"] = 0x66, ["kp7"] = 0x67, ["kp8"] = 0x68, ["kp9"] = 0x69,
        ["kpmul"] = 0x6A, ["kpplus"] = 0x6B, ["kpminus"] = 0x6D, ["kpdot"] = 0x6E, ["kpdiv"] = 0x6F,
        ["kpenter"] = 0x0D, ["kpclear"] = 0x0C, ["kpequals"] = 0xBB,
        ["shift"] = 0xA0, ["ctrl"] = 0xA2, ["option"] = 0xA4, ["alt"] = 0xA4, ["cmd"] = 0xA2, ["win"] = 0x5B,
    };

    /// <summary>Keys that need KEYEVENTF_EXTENDEDKEY (otherwise arrows act like numpad keys).</summary>
    private static readonly HashSet<ushort> Extended = new()
    {
        0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x6F, 0x5B, 0x5C, 0xA3, 0xA5,
    };

    static WindowsInput()
    {
        for (var i = 1; i <= 24; i++) Named[$"f{i}"] = (ushort)(0x70 + i - 1);
    }

    /// <summary>Mac shortcuts that have a different key combination on Windows.</summary>
    private static readonly Dictionary<string, (string[] Mods, string Key)> MacShortcuts = new()
    {
        ["cmd+["] = (new[] { "alt" }, "left"),               // browser back
        ["cmd+]"] = (new[] { "alt" }, "right"),              // browser forward
        ["ctrl+cmd+f"] = (Array.Empty<string>(), "f11"),     // full screen
        ["cmd+shift+h"] = (new[] { "alt" }, "home"),         // browser home
        ["cmd+q"] = (new[] { "alt" }, "f4"),                 // quit app
        ["cmd+tab"] = (new[] { "alt" }, "tab"),              // app switcher
        ["cmd+space"] = (new[] { "win" }, "s"),              // search
        ["ctrl+cmd+q"] = (new[] { "win" }, "l"),             // lock
        ["cmd+left"] = (Array.Empty<string>(), "home"),      // start of line
        ["cmd+right"] = (Array.Empty<string>(), "end"),      // end of line
        ["cmd+up"] = (new[] { "ctrl" }, "home"),             // top of document
        ["cmd+down"] = (new[] { "ctrl" }, "end"),            // end of document
        ["option+left"] = (new[] { "ctrl" }, "left"),        // previous word
        ["option+right"] = (new[] { "ctrl" }, "right"),      // next word
        ["option+backspace"] = (new[] { "ctrl" }, "backspace"),
        ["ctrl+up"] = (new[] { "win" }, "tab"),              // Mission Control → Task View
        ["ctrl+left"] = (new[] { "ctrl", "win" }, "left"),   // previous desktop
        ["ctrl+right"] = (new[] { "ctrl", "win" }, "right"), // next desktop
    };

    public void TypeText(string text)
    {
        var units = new char[2];
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value is '\n' or '\r') { Tap(Named["return"]); continue; }
            if (rune.Value == '\t') { Tap(Named["tab"]); continue; }
            var n = rune.EncodeToUtf16(units);
            var inputs = new List<INPUT>();
            for (var i = 0; i < n; i++) inputs.Add(Key(0, units[i], KEYEVENTF_UNICODE));
            for (var i = 0; i < n; i++) inputs.Add(Key(0, units[i], KEYEVENTF_UNICODE | KEYEVENTF_KEYUP));
            Send(inputs.ToArray());
        }
    }

    public void PressKey(string key, IReadOnlyCollection<string> mods)
    {
        var k = key.Length == 1 ? key : key.ToLowerInvariant();
        var modSet = Normalize(mods);

        // Mac-style "Cmd+Backspace" (delete to start of line)
        if (k == "backspace" && modSet.SetEquals(new[] { "cmd" }))
        {
            PressCombo(new[] { "shift" }, "home");
            Tap(Named["backspace"]);
            return;
        }

        var lookup = string.Join("+", modSet.OrderBy(Order)) + "+" + k.ToLowerInvariant();
        if (MacShortcuts.TryGetValue(lookup, out var mapped))
        {
            PressCombo(mapped.Mods, mapped.Key);
            return;
        }

        if (modSet.Count == 0 && key.Length == 1)
        {
            TypeText(key); // plain characters as Unicode: works with any keyboard layout
            return;
        }
        PressCombo(modSet.Select(m => m == "cmd" ? "ctrl" : m).Distinct().ToArray(), key);
    }

    private static int Order(string m) => m switch { "ctrl" => 0, "cmd" => 1, "option" => 2, "shift" => 3, "win" => 4, _ => 5 };

    private static HashSet<string> Normalize(IReadOnlyCollection<string> mods)
    {
        var set = new HashSet<string>();
        foreach (var m in mods)
        {
            switch (m.ToLowerInvariant())
            {
                case "cmd" or "command" or "meta": set.Add("cmd"); break;
                case "ctrl" or "control": set.Add("ctrl"); break;
                case "option" or "alt" or "opt": set.Add("option"); break;
                case "shift": set.Add("shift"); break;
                case "win" or "super": set.Add("win"); break;
            }
        }
        return set;
    }

    /// <summary>Presses modifiers, the key, then releases the modifiers.</summary>
    private void PressCombo(IEnumerable<string> mods, string key)
    {
        var modKeys = ModifierKeys(mods.ToList());
        ushort vk;
        var extraShift = false;
        if (Named.TryGetValue(key, out var named))
        {
            vk = named;
        }
        else if (key.Length == 1)
        {
            var scan = VkKeyScanW(key[0]);
            if (scan == -1) { TypeText(key); return; }
            vk = (ushort)(scan & 0xFF);
            extraShift = (scan & 0x100) != 0 && !modKeys.Contains(Named["shift"]);
        }
        else
        {
            return;
        }
        if (extraShift) modKeys.Add(Named["shift"]);

        PressModifiers(modKeys, true);
        Tap(vk, key == "kpenter");
        PressModifiers(modKeys, false);
    }

    private static List<ushort> ModifierKeys(IReadOnlyCollection<string> mods)
    {
        var keys = new List<ushort>();
        foreach (var m in Normalize(mods).OrderBy(Order))
        {
            var vk = m switch { "ctrl" or "cmd" => Named["ctrl"], "option" => Named["option"], "shift" => Named["shift"], "win" => Named["win"], _ => (ushort)0 };
            if (vk != 0 && !keys.Contains(vk)) keys.Add(vk);
        }
        return keys;
    }

    private void PressModifiers(List<ushort> keys, bool down)
    {
        if (keys.Count == 0) return;
        var seq = down ? keys : Enumerable.Reverse(keys).ToList();
        Send(seq.Select(vk => Key(vk, 0, (down ? 0 : KEYEVENTF_KEYUP) | (Extended.Contains(vk) ? KEYEVENTF_EXTENDEDKEY : 0))).ToArray());
    }

    public void Tap(ushort vk, bool forceExtended = false)
    {
        var ext = forceExtended || Extended.Contains(vk) ? KEYEVENTF_EXTENDEDKEY : 0;
        Send(Key(vk, 0, ext), Key(vk, 0, ext | KEYEVENTF_KEYUP));
    }

    /// <summary>Holds a key combination such as Win+D.</summary>
    public void Combo(string[] mods, string key) => PressCombo(mods, key);

    // ------------------------------------------------------------------ media keys

    public void MediaKey(string name)
    {
        ushort vk = name switch
        {
            "volup" => 0xAF, "voldown" => 0xAE, "mute" => 0xAD,
            "play" => 0xB3, "next" => 0xB0, "prev" => 0xB1,
            _ => 0,
        };
        if (vk != 0) Tap(vk, forceExtended: true);
    }

    // ------------------------------------------------------------------ helpers

    private static INPUT Mouse(uint flags, int dx = 0, int dy = 0, uint data = 0) => new()
    {
        type = INPUT_MOUSE,
        U = new InputUnion { mi = new MOUSEINPUT { dx = dx, dy = dy, mouseData = data, dwFlags = flags } },
    };

    private static INPUT Key(ushort vk, ushort scan, uint flags) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags } },
    };

    private static void Send(params INPUT[] inputs)
    {
        if (inputs.Length > 0) SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }
}
