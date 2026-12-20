using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace DesktopDog;

public sealed class Settings
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "DesktopDog";

    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopDog", "settings.json");

    public double Scale { get; set; } = 0.8;

    /// <summary>Minutes of PC use between break reminders; 0 turns them off.</summary>
    public int BreakMinutes { get; set; } = 50;

    /// <summary>Whether the dog may jump onto desktop icons.</summary>
    public bool ClimbIcons { get; set; } = true;

    /// <summary>Whether the dog may jump onto open windows.</summary>
    public bool ClimbWindows { get; set; } = true;

    /// <summary>Whether files and folders get a "Remove with ..." entry in their right-click menu.</summary>
    public bool FileMenu { get; set; } = true;

    /// <summary>When on, the dog only speaks when asked.</summary>
    public bool Quiet { get; set; }

    public static Settings Load()
    {
        try
        {
            var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
            settings.Scale = Math.Clamp(settings.Scale, 0.4, 2);
            settings.BreakMinutes = Math.Clamp(settings.BreakMinutes, 0, 600);
            return settings;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new Settings(); // first run, or an unreadable file
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Not worth interrupting the user; the choice still applies until they quit.
        }
    }

    /// <summary>Which copy of the app starts with Windows, if any.</summary>
    public static string? StartupPath
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return (key?.GetValue(RunName) as string)?.Trim('"');
        }
    }

    public static bool StartsWithWindows
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(RunName) is string;
            }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                return false;
            }
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue(RunName, throwOnMissingValue: false);
        }
    }
}
