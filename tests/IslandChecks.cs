using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Ashtro.IslandMode;
using Pose = Ashtro.Island.IslandPose;

namespace Ashtro;

sealed partial class Island
{
    // Only compiled in the test assembly.
    public void DrawTestFrame(IslandPose frame)
    {
        hover.Stop();
        CompositionTarget.Rendering -= Animate;
        Paint(frame);
        UpdateLayout();
    }
}

static class IslandChecks
{
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        Console.WriteLine("PASS " + description);
    }

    [DllImport("user32.dll")] static extern nint WindowFromPoint(Native.POINT point);

    [STAThread]
    static void Main(string[] args)
    {
        using var icon = Brand.TrayIcon();
        Check(icon.Width >= 16 && Brand.Logo.PixelWidth == 256, "tray and large logo frames");
        var s = new Island.HoverState();
        Check(s.Sample(0, false, false, 0, 8, 2) == Hidden, "ordinary app area stays hidden");
        Check(s.Sample(40, false, false, 94, 0, 2) == Expanded, "top edge reveals island");
        Check(s.Sample(240, false, false, -162, 180, 2) == Expanded, "can reach launcher buttons");
        Check(s.Sample(280, false, false, -500, 75, 2) == Expanded, "brief leave delay");
        Check(s.Sample(560, false, false, -500, 75, 2) == Hidden, "retract over apps");
        Check(s.Sample(600, true, false, 500, 75, 2) == Compact, "desktop always visible");
        Check(s.Sample(640, true, false, 30, 240, 212) == Expanded, "hover at saved position");
        s.Sample(680, true, false, -500, 75, 212);
        Check(s.Sample(980, true, false, -500, 75, 212) == Compact, "return to compact after hover");
        Check(s.Sample(1020, false, false, -500, 75, 2) == Hidden, "switch to app");
        Check(s.Sample(1060, false, true, 0, 0, 2) == Hidden, "fullscreen accidental hover");
        Check(s.Sample(1400, false, true, 0, 0, 2) == Expanded, "fullscreen deliberate hover");
        s.Reset();
        Check(s.Target == Hidden, "disable resets island");

        foreach (IslandMode a in Enum.GetValues<IslandMode>())
        foreach (IslandMode b in Enum.GetValues<IslandMode>())
        {
            if (a == b) continue;
            var start = Pose.For(a, 2);
            for (int step = 0; step <= 100; step++)
            {
                var p = start.To(Pose.For(b, 2), step / 100.0);
                if (p.Width <= 0 || p.Width > 500 || p.Height <= 0 || p.Bottom > 300 ||
                    p.Small < 0 || p.Small > 1 || p.Large < 0 || p.Large > 1 ||
                    p.To(start, 0) != p || p.To(start, 1) != start)
                    throw new Exception($"Invalid frame or reversal {a}->{b} at {step}: {p}");
            }
        }
        Console.WriteLine("PASS animation paths and interruptions");

        var app = new Application();
        var cfg = Settings.Load();
        cfg.OffsetY = 2;
        var window = new Island(cfg);
        bool activated = false;
        window.Activated += (_, _) => activated = true;
        window.Show();
        var hwnd = new WindowInteropHelper(window).Handle;
        window.Dispatcher.Invoke(() => {}, DispatcherPriority.Loaded);
        Check(!activated && Native.GetForegroundWindow() != hwnd, "overlay does not steal focus");
        foreach (var scale in new[] { 0.7, 1.6, 1.0 })
        {
            cfg.Scale = scale;
            cfg.OffsetY = scale == 1 ? 2 : 78;
            window.Apply();
            window.DrawTestFrame(Pose.For(Compact, cfg.OffsetY / scale));
            var root = (FrameworkElement)window.Content;
            Check(root.InputHitTest(new Point(window.Width / 2, cfg.OffsetY + 18 * scale)) != null,
                  $"compact hit area at scale {scale}");
            window.DrawTestFrame(Pose.For(Expanded, cfg.OffsetY / scale));
            Check(root.InputHitTest(new Point(window.Width / 2, cfg.OffsetY + 180 * scale)) != null,
                  $"expanded hit area at scale {scale}");
            window.DrawTestFrame(Pose.Hidden);
            Check(root.InputHitTest(new Point(window.Width / 2, cfg.OffsetY + 18 * scale)) == null,
                  $"hidden hit area at scale {scale}");
        }
        var screen = window.PointToScreen(new Point(window.Width / 2, 24));
        var center = new Native.POINT { X = (int)screen.X, Y = (int)screen.Y };
        Check(WindowFromPoint(center) != hwnd, "hidden area passes through to other windows");
        if (args.Length > 0) Preview(window, args[0]);
        window.Close();
    }

    static void Preview(Island window, string path)
    {
        var end = Pose.For(Expanded, 2);
        var frames = new[] { Pose.For(Compact, 2), Pose.Hidden.To(end,.22),
            Pose.Hidden.To(end,.33), Pose.Hidden.To(end,.46), Pose.Hidden.To(end,.72), end };
        var preview = new DrawingVisual();
        using (var dc = preview.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(125,149,178)), null, new Rect(0,0,1000,900));
            int i = 0;
            foreach (var frame in frames)
            {
                window.DrawTestFrame(frame);
                var image = new RenderTargetBitmap(500,300,96,96,PixelFormats.Pbgra32);
                image.Render(window);
                dc.DrawImage(image, new Rect((i%2)*500, (i/2)*300, 500,300));
                i++;
            }
        }
        var result = new RenderTargetBitmap(1000,900,96,96,PixelFormats.Pbgra32);
        result.Render(preview);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(result));
        using var output = File.Create(path);
        encoder.Save(output);
    }
}
