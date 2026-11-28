using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json.Nodes;
using Synco.Core;
using static Synco.Windows.Platform.Native;

namespace Synco.Windows.Platform;

/// <summary>Windows implementation of everything Synco does on the computer. UI thread only.</summary>
internal sealed class WindowsPlatform : IPlatform
{
    private readonly WindowsInput _input = new();
    private readonly Dictionary<string, string> _iconCache = new(StringComparer.OrdinalIgnoreCase);

    public string ComputerName { get; } = Environment.MachineName.Length > 0 ? FriendlyName() : "Windows PC";
    public string OsName => "Windows";
    // SendInput works for normal windows. (Windows blocks it only for apps running as administrator
    // while Synco isn't; run Synco as admin if you need to control those.)
    public bool InputAllowed => true;

    private static string FriendlyName()
    {
        // MachineName is upper-case NetBIOS ("DESKTOP-AB12CD"); the DNS host name keeps the user's casing.
        try
        {
            var dns = System.Net.Dns.GetHostName();
            return string.IsNullOrWhiteSpace(dns) ? Environment.MachineName : dns;
        }
        catch (Exception) { return Environment.MachineName; }
    }

    // ------------------------------------------------------------------ input

    public void MoveMouse(double dx, double dy) => _input.MoveMouse(dx, dy);
    public void MouseButton(string b, string a, IReadOnlyCollection<string> m, int? n) => _input.MouseButton(b, a, m);
    public void Scroll(double dx, double dy) => _input.Scroll(dx, dy);
    public void ReleaseAllButtons() => _input.ReleaseAllButtons();
    public void TypeText(string text) => _input.TypeText(text);
    public void PressKey(string key, IReadOnlyCollection<string> m) => _input.PressKey(key, m);
    public void MediaKey(string key) => _input.MediaKey(key);

    // ------------------------------------------------------------------ system / power

    public void SystemAction(string action)
    {
        switch (action)
        {
            case "sleep": SetSuspendState(false, false, false); break;
            case "displaysleep": PostMessage(HWND_BROADCAST, WM_SYSCOMMAND, SC_MONITORPOWER, new IntPtr(2)); break;
            case "lock": LockWorkStation(); break;
            case "logout": ExitWindowsEx(0 /* EWX_LOGOFF */, 0); break;
            case "restart": Run("shutdown.exe", "/r /t 0"); break;
            case "shutdown": Run("shutdown.exe", "/s /t 0"); break;
            case "missioncontrol" or "appexpose": _input.Combo(new[] { "win" }, "tab"); break; // Task View
            case "launchpad": _input.Tap(0x5B); break;                                        // Start
            case "desktop": _input.Combo(new[] { "win" }, "d"); break;
            case "appswitcher": _input.Combo(new[] { "alt" }, "tab"); break;
            case "spaceleft": _input.Combo(new[] { "ctrl", "win" }, "left"); break;           // virtual desktops
            case "spaceright": _input.Combo(new[] { "ctrl", "win" }, "right"); break;
            case "spotlight": _input.Combo(new[] { "win" }, "s"); break;
        }
    }

    private static void Run(string exe, string args)
    {
        Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false });
    }

    public void OpenUrl(string url)
    {
        var u = url.Trim();
        if (!u.Contains("://")) u = "https://" + u;
        if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https")) return;
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    // ------------------------------------------------------------------ apps

    private static string PinnedFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

    /// <summary>Taskbar-pinned apps (like the Mac's Dock) plus other apps with open windows.</summary>
    public JsonObject AppList()
    {
        var windows = TopLevelAppWindows();
        var runningPaths = new HashSet<string>(windows.Select(w => w.Path), StringComparer.OrdinalIgnoreCase);

        var dock = new JsonArray();
        var dockTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(PinnedFolder))
        {
            foreach (var lnk in Directory.GetFiles(PinnedFolder, "*.lnk").OrderBy(f => f))
            {
                var target = ShortcutTarget(lnk) ?? "";
                if (target.Length > 0) dockTargets.Add(target);
                dock.Add(new JsonObject
                {
                    ["id"] = lnk,
                    ["name"] = Path.GetFileNameWithoutExtension(lnk),
                    ["running"] = target.Length > 0 && runningPaths.Contains(target),
                    ["icon"] = Icon64(target.Length > 0 && File.Exists(target) ? target : lnk),
                });
            }
        }

        var other = new JsonArray();
        foreach (var group in windows.Where(w => !dockTargets.Contains(w.Path)).GroupBy(w => w.Path, StringComparer.OrdinalIgnoreCase))
        {
            var w = group.First();
            other.Add(new JsonObject
            {
                ["id"] = $"hwnd:{w.Handle.ToInt64()}",
                ["name"] = AppName(w.Path),
                ["running"] = true,
                ["icon"] = Icon64(w.Path),
            });
        }
        return new JsonObject { ["dock"] = dock, ["other"] = other };
    }

    public void OpenApp(string id)
    {
        if (id.StartsWith("hwnd:") && long.TryParse(id[5..], out var h))
        {
            Activate(new IntPtr(h));
            return;
        }
        if (!File.Exists(id)) return;
        // If the pinned app is already running, switch to it instead of starting another copy.
        var target = id.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ShortcutTarget(id) : id;
        if (target != null)
        {
            var existing = TopLevelAppWindows().FirstOrDefault(w => string.Equals(w.Path, target, StringComparison.OrdinalIgnoreCase));
            if (existing.Handle != IntPtr.Zero)
            {
                Activate(existing.Handle);
                return;
            }
        }
        Process.Start(new ProcessStartInfo(id) { UseShellExecute = true });
    }

    private void Activate(IntPtr hwnd)
    {
        if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
        // Windows only lets the app that received the last input change the foreground window;
        // a synthetic Alt press satisfies that rule.
        _input.Tap(0x12);
        SetForegroundWindow(hwnd);
    }

    private readonly record struct AppWindow(IntPtr Handle, string Path);

    private static List<AppWindow> TopLevelAppWindows()
    {
        var list = new List<AppWindow>();
        var self = Environment.ProcessId;
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == self || p.MainWindowHandle == IntPtr.Zero || string.IsNullOrEmpty(p.MainWindowTitle)) continue;
                if (!IsWindowVisible(p.MainWindowHandle)) continue;
                var path = ProcessPath((uint)p.Id);
                if (path == null || path.EndsWith(@"\explorer.exe", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(@"\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new AppWindow(p.MainWindowHandle, path));
            }
            catch (Exception) { /* process exited or access denied */ }
            finally { p.Dispose(); }
        }
        return list;
    }

    private static string? ShortcutTarget(string lnk)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return null;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic shortcut = shell.CreateShortcut(lnk);
            string target = shortcut.TargetPath;
            return string.IsNullOrWhiteSpace(target) ? null : target;
        }
        catch (Exception) { return null; }
    }

    private static string AppName(string exePath)
    {
        try
        {
            var desc = FileVersionInfo.GetVersionInfo(exePath).FileDescription;
            if (!string.IsNullOrWhiteSpace(desc)) return desc.Trim();
        }
        catch (Exception) { }
        return Path.GetFileNameWithoutExtension(exePath);
    }

    /// <summary>The file's icon as a 64×64 base64 PNG (cached).</summary>
    private string Icon64(string path) => IconBase64(path, 64);

    private string IconBase64(string path, int size)
    {
        var key = $"{path}#{size}";
        if (_iconCache.TryGetValue(key, out var hit)) return hit;
        var result = "";
        try
        {
            using var icon = Icon.ExtractAssociatedIcon(path);
            if (icon != null)
            {
                using var src = icon.ToBitmap();
                using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(src, new Rectangle(0, 0, size, size));
                }
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                result = Convert.ToBase64String(ms.ToArray());
            }
        }
        catch (Exception) { }
        _iconCache[key] = result;
        return result;
    }

    // ------------------------------------------------------------------ focus

    public FocusInfo? GetFocus()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out var pid);
        var path = ProcessPath(pid);
        var title = WindowTitle(hwnd);
        if (path == null) return new FocusInfo(title, title, "");
        return new FocusInfo(AppName(path), title, IconBase64(path, 48));
    }

    // ------------------------------------------------------------------ clipboard (UI thread = STA)

    public void SetClipboard(string text)
    {
        for (var i = 0; i < 5; i++)
        {
            try { Clipboard.SetText(text.Length == 0 ? " " : text); return; }
            catch (System.Runtime.InteropServices.ExternalException) { Thread.Sleep(30); } // another app holds it
        }
    }

    public string GetClipboard()
    {
        for (var i = 0; i < 5; i++)
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
            catch (System.Runtime.InteropServices.ExternalException) { Thread.Sleep(30); }
        }
        return "";
    }
}
