using System.Security.Cryptography;
using System.Text.Json;

namespace Synco.Core;

/// <summary>Persisted preferences (%APPDATA%\Synco\settings.json on Windows).</summary>
public sealed class Settings
{
    public bool RequireAuth { get; set; } = true;
    public string ConnectionCode { get; set; } = NewCode();
    public bool SilentMode { get; set; }
    public string RecentDevice { get; set; } = "None";

    private string? _path;

    public static string NewCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    public static Settings Load(string folder)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "settings.json");
        Settings s;
        try
        {
            s = File.Exists(path) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new Settings() : new Settings();
        }
        catch (Exception)
        {
            s = new Settings();
        }
        if (s.ConnectionCode.Length != 6 || !s.ConnectionCode.All(char.IsDigit)) s.ConnectionCode = NewCode();
        s._path = path;
        s.Save();
        return s;
    }

    public void Save()
    {
        if (_path == null) return;
        try
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (IOException) { /* best effort */ }
    }
}
