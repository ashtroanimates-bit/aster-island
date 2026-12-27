using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ashtro;

/// <summary>Original abstract wallpapers, drawn once at screen resolution. No bundled or third-party images.</summary>
static class Wallpapers
{
    public static readonly (string Id, string Name, int[] Colors)[] All =
    {
        ("waves", "Waves", new[] { 0x1b3a8f, 0x4f7fe0, 0x7b4fc9, 0xd9468f, 0xf0643c, 0xffb547 }),
        ("dunes", "Dunes", new[] { 0x6fa8d8, 0xf3d9b1, 0xe8b377, 0xcf7f4e, 0x9c4f3a, 0x4f2a2c }),
        ("night", "Night", new[] { 0x05071a, 0x1a1c4b, 0x2e2a72, 0x4a2f7f, 0x1d2b64, 0x0a0f2c }),
        ("lagoon", "Lagoon", new[] { 0xbfeee6, 0x6fd3d0, 0x2fa7bf, 0x1c74a8, 0x15487f, 0x0c2450 }),
    };

    static Color C(int v) => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    public static BitmapSource Render(string id, int w, int h)
    {
        var p = All[0];
        foreach (var x in All) if (x.Id == id) p = x;
        var k = p.Colors;
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(C(k[0]), C(k[1]), 70), null, new Rect(0, 0, w, h));
            for (int i = 1; i < 6; i++)
            {
                double y = h * (0.16 + 0.15 * i), dir = i % 2 == 0 ? 1 : -1;
                var g = new StreamGeometry();
                using (var s = g.Open())
                {
                    s.BeginFigure(new Point(0, y + dir * h * 0.09), true, true);
                    s.BezierTo(new Point(w * 0.28, y - dir * h * 0.20), new Point(w * 0.46, y + dir * h * 0.06), new Point(w * 0.62, y - h * 0.03), true, true);
                    s.BezierTo(new Point(w * 0.78, y - h * (0.06 + dir * 0.06)), new Point(w * 0.86, y + dir * h * 0.10), new Point(w, y - dir * h * 0.13), true, true);
                    s.LineTo(new Point(w, h), true, false);
                    s.LineTo(new Point(0, h), true, false);
                }
                Color c = C(k[i]), next = C(k[Math.Min(i + 1, 5)]);
                var fill = new LinearGradientBrush { StartPoint = new Point(i % 2, 0), EndPoint = new Point(1 - i % 2, 1) };
                fill.GradientStops.Add(new GradientStop(Mix(c, Colors.White, 0.16), 0));
                fill.GradientStops.Add(new GradientStop(c, 0.4));
                fill.GradientStops.Add(new GradientStop(Mix(c, next, 0.7), 1));
                // Soft shadow above each ridge.
                for (int e = 5; e >= 1; e--)
                    dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(9, 0, 0, 20)), e * h * 0.008), g);
                dc.DrawGeometry(fill, new Pen(new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), 1.5), g);
            }
        }
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(v);
        bmp.Freeze();
        return bmp;
    }
}

/// <summary>Still wallpaper parented into the desktop, behind the icons. The Windows setting is never changed.</summary>
sealed class WallWindow
{
    readonly Settings cfg;
    HwndSource source;
    IntPtr host;
    string shown;

    public WallWindow(Settings s) => cfg = s;

    public bool Alive => source != null && Native.IsWindow(host);

    public void Start()
    {
        Stop();
        var progman = Native.FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return;
        Native.SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out _);

        // Windows 11 24H2+: icons live inside Progman. Older: a WorkerW sibling behind the icons.
        IntPtr parent = progman, after = Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (after == IntPtr.Zero)
        {
            IntPtr worker = IntPtr.Zero;
            Native.EnumWindows((h, _) =>
            {
                if (Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                    worker = Native.FindWindowEx(IntPtr.Zero, h, "WorkerW", null);
                return true;
            }, IntPtr.Zero);
            if (worker != IntPtr.Zero) parent = worker;
            after = IntPtr.Zero;
        }

        var bounds = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
        var origin = new Native.POINT { X = bounds.X, Y = bounds.Y };
        Native.ScreenToClient(parent, ref origin);
        // WPF strips WS_EX_LAYERED from its own windows, so a plain layered child hosts it (required on 24H2+).
        host = Native.CreateWindowEx(0x80000 | 0x80 | 0x08000000, "Static", "Ashtro Sky Host", 0x40000000 | 0x10000000 | 0x02000000,
            origin.X, origin.Y, bounds.Width, bounds.Height, parent, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (host == IntPtr.Zero) return;
        Native.SetLayeredWindowAttributes(host, 0, 255, 2);
        Native.SetWindowPos(host, after == IntPtr.Zero ? new IntPtr(1) : after, origin.X, origin.Y, bounds.Width, bounds.Height, 0x10);
        source = new HwndSource(new HwndSourceParameters("Ashtro Wall")
        {
            ParentWindow = host,
            WindowStyle = 0x40000000 | 0x10000000, // child, visible
            Width = bounds.Width, Height = bounds.Height,
        });
        shown = null;
        Apply();
    }

    public void Apply()
    {
        if (!Alive) return;
        var key = cfg.Wallpaper + "|" + cfg.MediaPath;
        if (shown == key) return;
        shown = key;
        var bounds = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
        BitmapSource picture = null;
        if (cfg.Wallpaper == "custom" && File.Exists(cfg.MediaPath))
            try
            {
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.DecodePixelWidth = bounds.Width;
                img.UriSource = new Uri(cfg.MediaPath);
                img.EndInit();
                picture = img;
            }
            catch (Exception e) { Settings.Log(e); }
        picture ??= Wallpapers.Render(cfg.Wallpaper, bounds.Width, bounds.Height);
        source.RootVisual = new Image { Source = picture, Stretch = Stretch.UniformToFill };
    }

    public void Stop()
    {
        if (source == null) return;
        source.Dispose();
        Native.DestroyWindow(host);
        host = IntPtr.Zero;
        source = null;
        // Repaint the desktop; the wallpaper setting itself is never touched.
        Native.RedrawWindow(Native.FindWindow("Progman", null), IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0080);
    }
}
