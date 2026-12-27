using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;


namespace Ashtro;

sealed class App : Application
{
    const string Id = "AshtroDesktop.Instance";
    Settings cfg;
    Island island;
    WallWindow wall;
    ControlPanel panel;
    Forms.NotifyIcon tray;
    Forms.ToolStripMenuItem islandItem, wallItem;
    readonly DispatcherTimer monitor = new() { Interval = TimeSpan.FromSeconds(1) };

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--render") { Render(args[1]); return; }

        using var mutex = new Mutex(true, Id, out var first);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, Id + ".Show");
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, Id + ".Quit");
        if (args.Contains("--quit")) { if (!first) quit.Set(); return; }
        if (!first) { show.Set(); return; }

        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Settings.Log(e.Exception); e.Handled = true; };
        app.Startup += (_, _) =>
        {
            app.Begin(!args.Contains("--background"));
            ThreadPool.RegisterWaitForSingleObject(show, (_, _) => app.Dispatcher.BeginInvoke(app.ShowPanel), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => app.Dispatcher.BeginInvoke(app.Quit), null, -1, false);
        };
        app.Run();
    }

    void Begin(bool showPanel)
    {
        cfg = Settings.Load();
        cfg.Save();
        island = new Island(cfg);
        island.OpenSettings += ShowPanel;
        wall = new WallWindow(cfg);
        BuildTray();
        monitor.Tick += (_, _) => Monitor_();
        monitor.Start();
        ApplyAll();
        if (showPanel) ShowPanel();
    }

    /// <summary>Re-applies every setting; called after any change.</summary>
    public void ApplyAll()
    {
        island.Apply();
        if (cfg.WallEnabled)
        {
            if (!wall.Alive) wall.Start(); else wall.Apply();
        }
        else wall.Stop();
        islandItem.Checked = cfg.IslandEnabled;
        wallItem.Checked = cfg.WallEnabled;
        Monitor_();
        cfg.Save();
    }

    void Monitor_()
    {
        bool full = Native.FullscreenActive();
        island.Fullscreen = full;
        bool visible = cfg.IslandEnabled;
        if (visible != island.IsVisible) { if (visible) island.Show(); else island.Hide(); }
        if (!cfg.WallEnabled) return;
        if (!wall.Alive) wall.Start(); // explorer restarted
    }

    void BuildTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open control panel", null, (_, _) => ShowPanel());
        islandItem = new Forms.ToolStripMenuItem("Ashtro Island", null, (_, _) => { cfg.IslandEnabled = !cfg.IslandEnabled; Changed(); });
        wallItem = new Forms.ToolStripMenuItem("Ashtro Wallpaper", null, (_, _) => { cfg.WallEnabled = !cfg.WallEnabled; Changed(); });
        menu.Items.Add(islandItem);
        menu.Items.Add(wallItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Quit());
        tray = new Forms.NotifyIcon { Icon = Brand.TrayIcon(), Text = "Ashtro Desktop", Visible = true, ContextMenuStrip = menu };
        tray.DoubleClick += (_, _) => ShowPanel();
    }

    void Changed() { ApplyAll(); panel?.Reload(); }

    public void ShowPanel()
    {
        if (panel == null)
        {
            panel = new ControlPanel(cfg, ApplyAll, Quit);
            panel.Closed += (_, _) => panel = null;
        }
        panel.Show();
        panel.WindowState = WindowState.Normal;
        panel.Activate();
    }

    public void Quit()
    {
        monitor.Stop();
        wall?.Stop();
        if (tray != null) { tray.Visible = false; tray.Icon?.Dispose(); tray.Dispose(); }
        cfg?.Save();
        Shutdown();
    }

    // Developer self-test: export the built-in wallpapers as PNG files.
    static void Render(string dir)
    {
        Directory.CreateDirectory(dir);
        new Island(Settings.Load()).Snapshot(dir);
        foreach (var w in Wallpapers.All)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(Wallpapers.Render(w.Id, 2560, 1440)));
            using var f = File.Create(Path.Combine(dir, w.Id + ".png"));
            enc.Save(f);
        }
    }
}
