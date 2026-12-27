using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Ashtro;

public class LaunchItem { public string Name { get; set; } public string Path { get; set; } }

public class Settings
{
    public bool IslandEnabled { get; set; } = true;
    public bool WallEnabled { get; set; } = true;
    public double Scale { get; set; } = 1.0;
    public double OffsetX { get; set; } = 0;     // from screen centre, DIPs
    public double OffsetY { get; set; } = 8;
    public bool HideOnFullscreen { get; set; } = true;
    public string Wallpaper { get; set; } = "waves"; // waves | dunes | night | lagoon | custom
    public string MediaPath { get; set; } = "";
    public List<LaunchItem> Apps { get; set; }

    // Portable: beside the exe; falls back to %APPDATA% when that folder is read-only.
    static readonly string Dir = DataFolder();
    static string File_ => Path.Combine(Dir, "settings.json");

    static string DataFolder()
    {
        try
        {
            var d = Path.Combine(AppContext.BaseDirectory, "data");
            Directory.CreateDirectory(d);
            System.IO.File.WriteAllText(Path.Combine(d, ".write"), "");
            return d;
        }
        catch
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AshtroDesktop");
        }
    }

    public static Settings Load()
    {
        Settings s = null;
        try { if (File.Exists(File_)) s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_)); }
        catch (Exception e) { Log(e); }
        s ??= new Settings();
        s.Scale = Math.Clamp(s.Scale, 0.7, 1.6);
        s.Apps ??= new List<LaunchItem>
        {
            new() { Name = "Files", Path = "explorer.exe" },
            new() { Name = "Web", Path = "https://www.google.com" },
            new() { Name = "Notes", Path = "notepad.exe" },
            new() { Name = "Calc", Path = "calc.exe" },
            new() { Name = "Settings", Path = "ms-settings:" },
        };
        return s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(File_, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e) { Log(e); }
    }

    public static void Log(Exception e)
    {
        try { Directory.CreateDirectory(Dir); File.AppendAllText(Path.Combine(Dir, "error.log"), $"{DateTime.Now:s} {e}\n"); }
        catch { }
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool Startup
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("AshtroDesktop") != null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("AshtroDesktop", $"\"{Environment.ProcessPath}\" --background");
            else k.DeleteValue("AshtroDesktop", false);
        }
    }
}
