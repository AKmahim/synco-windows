using System.Text.Json.Nodes;

namespace Synco.Core;

public sealed record FocusInfo(string App, string Title, string IconBase64);

/// <summary>
/// Everything that touches the operating system. Synco.Windows implements it with Win32;
/// the DevHost uses a logging fake so the server can be tested on any OS.
/// All calls arrive on the dispatcher (UI) thread.
/// </summary>
public interface IPlatform
{
    string ComputerName { get; }
    /// <summary>"Windows" or "macOS"; phones adapt labels (Win/Alt vs Cmd/Option).</summary>
    string OsName { get; }
    /// <summary>False if the OS is blocking input injection (shown as a warning on the phone).</summary>
    bool InputAllowed { get; }

    void MoveMouse(double dx, double dy);
    /// <param name="button">"l", "r" or "m"</param>
    /// <param name="action">"click", "down", "up" or "dbl"</param>
    void MouseButton(string button, string action, IReadOnlyCollection<string> modifiers, int? clickCount);
    /// <summary>Pixels; positive y scrolls towards the top of the document.</summary>
    void Scroll(double dx, double dy);
    void ReleaseAllButtons();

    void TypeText(string text);
    /// <summary>Named key ("return", "f5", "left", …) or a single character, with modifiers.</summary>
    void PressKey(string key, IReadOnlyCollection<string> modifiers);
    void MediaKey(string key);
    void SystemAction(string action);

    void OpenUrl(string url);
    void OpenApp(string id);
    /// <summary>{"dock": [...], "other": [...]} with id, name, running, icon (base64 PNG).</summary>
    JsonObject AppList();
    FocusInfo? GetFocus();

    void SetClipboard(string text);
    string GetClipboard();
}

/// <summary>Runs work on the single thread that owns sessions and the platform (the UI thread on Windows).</summary>
public interface IDispatcher
{
    void Post(Action action);
}
