using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Ashtro;

/// <summary>Floating pill. The window has a fixed size; transparent pixels are click-through.</summary>
sealed partial class Island : Window
{
    const double CW = 196, CH = 34, EW = 372, EH = 214, Pad = 30, Inner = EW - 40;

    readonly Settings cfg;
    readonly Media media = new();
    readonly SystemStats stats = new();
    readonly Border pill;
    readonly Grid compact, expanded;
    readonly ScaleTransform scale = new();
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer hover = new() { Interval = TimeSpan.FromMilliseconds(40) };
    bool open, dragging, barsOn;

    TextBlock cTime, cDate, clock, title, artist, playGlyph, elapsed, remaining;
    Border cArt, art;
    StackPanel launcher;
    Grid progress;
    Rectangle played;
    readonly Spectrum cBars = new(14), bars = new(20);
    readonly Ring[] rings = { new("CPU", Rgb(10, 132, 255)), new("GPU", Rgb(255, 69, 58)), new("RAM", Rgb(48, 209, 88)) };

    public event Action OpenSettings;

    static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    public Island(Settings s)
    {
        cfg = s;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        Foreground = Brushes.White;
        Title = "Ashtro Island";

        compact = BuildCompact();
        expanded = BuildExpanded();
        expanded.Opacity = 0;
        expanded.Visibility = Visibility.Hidden;

        var host = new Grid();
        host.Children.Add(compact);
        host.Children.Add(expanded);
        pill = new Border
        {
            Width = CW, Height = CH,
            CornerRadius = new CornerRadius(CH / 2),
            Background = Brushes.Black,
            Child = host,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
        };
        // Clip content to the rounded shape while it morphs.
        pill.SizeChanged += (_, _) =>
        {
            var r = pill.CornerRadius.TopLeft;
            host.Clip = new RectangleGeometry(new Rect(0, 0, pill.ActualWidth, pill.ActualHeight), r, r);
        };
        // Shadow lives on a sibling so text stays crisp.
        var shadow = new Border
        {
            Background = Brushes.Black,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 7, Direction = 270, Opacity = 0.4 },
        };
        foreach (var dp in new[] { (WidthProperty, "ActualWidth"), (HeightProperty, "ActualHeight"), (Border.CornerRadiusProperty, "CornerRadius") })
            shadow.SetBinding(dp.Item1, new System.Windows.Data.Binding(dp.Item2) { Source = pill });
        var root = new Grid { LayoutTransform = scale, RenderTransform = travel, VerticalAlignment = VerticalAlignment.Top };
        root.Children.Add(shadow);
        root.Children.Add(pill);
        var layer = new Grid { ClipToBounds = true };
        layer.Children.Add(root);
        neck.Fill = pill.Background;
        layer.Children.Add(neck);
        Content = layer;
        Paint(IslandPose.Hidden);
        hover.Tick += (_, _) => CheckHover();
        pill.MouseLeftButtonDown += Drag;
        pill.MouseRightButtonUp += (_, _) => OpenSettings?.Invoke();

        media.Changed += ShowMedia;
        media.Start();
        tick.Tick += (_, _) => Update();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { CheckHover(); hover.Start(); }
            else { hover.Stop(); ResetMotion(); }
        };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
        Closed += (_, _) =>
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            hover.Stop();
            ResetMotion();
        };
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            var ex = Native.GetWindowLong(h, -20).ToInt64() | 0x80 | 0x08000000; // toolwindow, no-activate
            Native.SetWindowLong(h, -20, new IntPtr(ex));
        };
        Apply();
        ShowMedia();
        Update();
    }

    /// <summary>Developer self-test: draw the compact and expanded island with sample data.</summary>
    public void Snapshot(string dir)
    {
        foreach (var (mode, music) in new[] { (IslandMode.Compact, false), (IslandMode.Compact, true), (IslandMode.Expanded, true) })
        {
            media.Title = music ? "Sample Song With A Fairly Long Name" : null;
            media.Artist = "Sample Artist";
            media.Playing = music;
            open = mode == IslandMode.Expanded;
            ShowMedia();
            foreach (var r in rings) r.Value = 42;
            progress.Opacity = 1; elapsed.Text = "1:12"; remaining.Text = "-2:31"; played.BeginAnimation(WidthProperty, null); played.Width = 90;
            Paint(IslandPose.For(mode, 8));
            var view = (FrameworkElement)Content;
            var size = new Size(EW + Pad * 2, EH + Pad + 8);
            view.Measure(size); view.Arrange(new Rect(size)); view.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)size.Width * 2, (int)size.Height * 2, 192, 192, PixelFormats.Pbgra32);
            bmp.Render(view);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var f = File.Create(System.IO.Path.Combine(dir, $"island_{mode}_{music}.png"));
            enc.Save(f);
        }
    }

    public void Apply()
    {
        Place();
        BuildLauncher();
    }

    void DisplayChanged(object sender, EventArgs e) => Dispatcher.BeginInvoke(Place);

    void Place()
    {
        scale.ScaleX = scale.ScaleY = cfg.Scale;
        Width = (EW + Pad * 2) * cfg.Scale;
        Height = HomeTop + (EH + Pad) * cfg.Scale;
        Left = (SystemParameters.PrimaryScreenWidth - Width) / 2 + cfg.OffsetX;
        Top = 0;
        CompositionTarget.Rendering -= Animate;
        Paint(IslandPose.For(pointer.Target, HomeTop / cfg.Scale));
    }

    void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 1 || Keyboard.Modifiers != ModifierKeys.Control) return;
        dragging = true;
        try
        {
            DragMove();
            cfg.OffsetX = Left - (SystemParameters.PrimaryScreenWidth - Width) / 2;
            cfg.OffsetY = Math.Max(0, HomeTop + Top);
            Place();
            cfg.Save();
        }
        finally { dragging = false; }
    }

    static TextBlock Text(double size, double opacity = 1, FontWeight? w = null) => new()
    {
        FontSize = size, Opacity = opacity, FontWeight = w ?? FontWeights.Normal,
        TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
    };

    static TextBlock Glyph(string g, double size) => new()
    {
        Text = g, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = size,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };

    static Border ArtBox(double size, double radius) =>
        new() { Width = size, Height = size, CornerRadius = new CornerRadius(radius) };

    Grid BuildCompact()
    {
        var g = new Grid { Width = CW, Height = CH, VerticalAlignment = VerticalAlignment.Top };
        cArt = ArtBox(22, 7);
        cTime = Text(13, 1, FontWeights.SemiBold);
        cDate = Text(12, 0.55);
        foreach (var (el, left) in new (FrameworkElement, bool)[] { (cArt, true), (cTime, true), (cBars, false), (cDate, false) })
        {
            el.HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            el.VerticalAlignment = VerticalAlignment.Center;
            el.Margin = new Thickness(left ? 8 : 0, 0, left ? 0 : 12, 0);
            g.Children.Add(el);
        }
        cTime.Margin = new Thickness(38, 0, 0, 0);
        return g;
    }

    Grid BuildExpanded()
    {
        var stack = new StackPanel { Width = Inner, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 9, 0, 0) };

        clock = Text(11, 0.45, FontWeights.SemiBold);
        clock.HorizontalAlignment = HorizontalAlignment.Center;
        stack.Children.Add(clock);

        var music = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        art = ArtBox(54, 13);
        music.Children.Add(art);
        DockPanel.SetDock(bars, Dock.Right);
        music.Children.Add(bars);
        var names = new StackPanel { Margin = new Thickness(12, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        title = Text(14, 1, FontWeights.SemiBold);
        artist = Text(13, 0.5);
        names.Children.Add(title);
        names.Children.Add(artist);
        music.Children.Add(names);
        stack.Children.Add(music);

        progress = new Grid { Margin = new Thickness(0, 9, 0, 0), Height = 14 };
        elapsed = Text(10, 0.5);
        remaining = Text(10, 0.5);
        remaining.HorizontalAlignment = HorizontalAlignment.Right;
        var track = new Grid { Height = 6, Width = Inner - 84 };
        track.Children.Add(new Rectangle { RadiusX = 3, RadiusY = 3, Fill = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)) });
        played = new Rectangle { RadiusX = 3, RadiusY = 3, Fill = Brushes.White, Opacity = 0.85, Width = 0, HorizontalAlignment = HorizontalAlignment.Left };
        track.Children.Add(played);
        progress.Children.Add(elapsed);
        progress.Children.Add(track);
        progress.Children.Add(remaining);
        stack.Children.Add(progress);

        var controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
        controls.Children.Add(Press(Glyph("\uF8AC", 20), 56, 36, media.Prev));
        playGlyph = Glyph("\uF5B0", 24);
        controls.Children.Add(Press(playGlyph, 56, 36, media.Toggle));
        controls.Children.Add(Press(Glyph("\uF8AD", 20), 56, 36, media.Next));
        stack.Children.Add(controls);

        var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0), Height = 42 };
        var meters = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(meters, Dock.Right);
        foreach (var r in rings) meters.Children.Add(r);
        bottom.Children.Add(meters);
        launcher = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        bottom.Children.Add(launcher);
        stack.Children.Add(bottom);

        var g = new Grid { Width = EW, Height = EH, VerticalAlignment = VerticalAlignment.Top };
        g.Children.Add(stack);
        return g;
    }

    /// <summary>Round button that lights up on hover and springs when pressed.</summary>
    static Border Press(UIElement child, double w, double h, Action click, byte idle = 0)
    {
        var fill = new SolidColorBrush(Color.FromArgb(idle, 255, 255, 255));
        var zoom = new ScaleTransform();
        var b = new Border
        {
            Width = w, Height = h, CornerRadius = new CornerRadius(h / 2), Background = fill, Child = child,
            Cursor = Cursors.Hand, RenderTransform = zoom, RenderTransformOrigin = new Point(0.5, 0.5),
        };
        void Scale(double to, IEasingFunction ease = null)
        {
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ease == null ? 90 : 320)) { EasingFunction = ease };
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        void Light(byte alpha) => fill.BeginAnimation(SolidColorBrush.ColorProperty,
            new ColorAnimation(Color.FromArgb(alpha, 255, 255, 255), TimeSpan.FromMilliseconds(130)));
        b.MouseEnter += (_, _) => Light((byte)(idle + 36));
        b.MouseLeave += (_, _) => { Light(idle); Scale(1); };
        b.MouseLeftButtonDown += (_, e) => { e.Handled = true; Scale(0.84); };
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; Scale(1, new BackEase { Amplitude = 0.7 }); click(); };
        return b;
    }

    void BuildLauncher()
    {
        launcher.Children.Clear();
        foreach (var app in cfg.Apps)
        {
            if (launcher.Children.Count >= 5) break;
            var b = Press(AppIcon(app.Path), 34, 34, () =>
            {
                try { Process.Start(new ProcessStartInfo(app.Path) { UseShellExecute = true }); }
                catch (Exception ex) { Settings.Log(ex); }
            }, 24);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.ToolTip = app.Name;
            launcher.Children.Add(b);
        }
    }

    static UIElement AppIcon(string path)
    {
        if (path.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return Glyph("\uE774", 16);
        if (path.StartsWith("ms-settings", StringComparison.OrdinalIgnoreCase)) return Glyph("\uE713", 16);
        try
        {
            var full = path;
            if (!File.Exists(full)) full = System.IO.Path.Combine(Environment.SystemDirectory, path);
            if (!File.Exists(full)) full = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), path);
            using var icon = System.Drawing.Icon.ExtractAssociatedIcon(full);
            var src = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            return new Image { Source = src, Width = 20, Height = 20 };
        }
        catch { return Glyph("\uE8A5", 16); }
    }

    void ShowMedia()
    {
        bool any = !string.IsNullOrEmpty(media.Title);
        bool changed = title.Text != (any ? media.Title : "Nothing playing");
        title.Text = any ? media.Title : "Nothing playing";
        artist.Text = any ? media.Artist : "Play something in any app";
        playGlyph.Text = media.Playing ? "\uF8AE" : "\uF5B0";
        Brush fill = new ImageBrush(media.Art ?? Brand.Logo) { Stretch = Stretch.UniformToFill };
        art.Background = cArt.Background = fill;

        cBars.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        cTime.Visibility = cDate.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        bars.Opacity = any ? 1 : 0;
        cBars.Color = bars.Color = Accent(media.Art);
        if (changed && any)
            foreach (var el in new UIElement[] { art, cArt, title, artist })
                el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, el == artist ? 0.5 : 1, TimeSpan.FromMilliseconds(450)) { FillBehavior = FillBehavior.Stop });
        SyncBars(pose.Bottom > 0);
        Update();
    }

    // Average artwork colour, brightened so it reads on black.
    static Color Accent(BitmapSource img)
    {
        if (img == null) return Colors.White;
        var one = new FormatConvertedBitmap(new TransformedBitmap(img, new ScaleTransform(8.0 / img.PixelWidth, 8.0 / img.PixelHeight)), PixelFormats.Bgra32, null, 0);
        var px = new byte[one.PixelWidth * one.PixelHeight * 4];
        one.CopyPixels(px, one.PixelWidth * 4, 0);
        double r = 0, g = 0, b = 0;
        for (int i = 0; i < px.Length; i += 4) { b += px[i]; g += px[i + 1]; r += px[i + 2]; }
        double k = 235 / Math.Max(1, Math.Max(r, Math.Max(g, b)));
        return Rgb((byte)(r * k), (byte)(g * k), (byte)(b * k));
    }

    void SyncBars(bool visible)
    {
        bool on = visible && media.Playing && SystemParameters.ClientAreaAnimation;
        if (on == barsOn) return;
        barsOn = on;
        cBars.Run(on);
        bars.Run(on);
    }

    static string Clock(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    void Update()
    {
        var now = DateTime.Now;
        cTime.Text = now.ToString("t");
        cDate.Text = now.ToString("ddd d");
        clock.Text = $"{now:t}  ·  {now:dddd, d MMMM}";
        if (!open) return;

        var (pos, length) = media.Timeline();
        progress.Opacity = length > TimeSpan.Zero ? 1 : 0;
        if (length > TimeSpan.Zero)
        {
            elapsed.Text = Clock(pos);
            remaining.Text = "-" + Clock(length - pos);
            played.BeginAnimation(WidthProperty, new DoubleAnimation((Inner - 84) * (pos / length), TimeSpan.FromMilliseconds(300)));
        }
        rings[0].Value = stats.Cpu();
        rings[1].Value = stats.Gpu();
        rings[2].Value = SystemStats.Ram();
    }
}

/// <summary>Four bouncing bars, as shown for music in the Dynamic Island.</summary>
sealed class Spectrum : StackPanel
{
    readonly SolidColorBrush brush = new(Colors.White);
    readonly ScaleTransform[] scales = new ScaleTransform[4];

    public Spectrum(double height)
    {
        Orientation = Orientation.Horizontal;
        Height = height;
        VerticalAlignment = VerticalAlignment.Center;
        for (int i = 0; i < 4; i++)
        {
            scales[i] = new ScaleTransform(1, 0.22);
            Children.Add(new Rectangle
            {
                Width = 3, Height = height, RadiusX = 1.5, RadiusY = 1.5, Fill = brush, Margin = new Thickness(1, 0, 1, 0),
                RenderTransform = scales[i], RenderTransformOrigin = new Point(0.5, 0.5),
            });
        }
    }

    public Color Color { set => brush.Color = value; }

    public void Run(bool on)
    {
        int[] ms = { 420, 310, 510, 370 };
        for (int i = 0; i < 4; i++)
        {
            DoubleAnimation a = null;
            if (on)
            {
                a = new DoubleAnimation(0.25, 0.65 + 0.1 * ((i * 3) % 4), TimeSpan.FromMilliseconds(ms[i]))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
                Timeline.SetDesiredFrameRate(a, 30);
            }
            scales[i].BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
    }
}

/// <summary>Small activity-style ring for a percentage.</summary>
sealed class Ring : FrameworkElement
{
    readonly string label;
    readonly Color color;
    double value = -1;

    public Ring(string name, Color c) { label = name; color = c; Width = 40; Height = 42; }

    public double Value
    {
        set { if (Math.Abs(value - this.value) >= 0.5) { this.value = value; InvalidateVisual(); } }
    }

    protected override void OnRender(DrawingContext dc)
    {
        var c = new Point(20, 15);
        const double r = 13;
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(60, color.R, color.G, color.B)), 3.5), c, r, r);
        if (value > 0)
        {
            double a = Math.Min(value, 99.9) / 100 * 2 * Math.PI;
            var g = new StreamGeometry();
            using (var x = g.Open())
            {
                x.BeginFigure(new Point(c.X, c.Y - r), false, false);
                x.ArcTo(new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true, false);
            }
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(color), 3.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
        }
        Write(dc, value < 0 ? "–" : $"{value:0}", 10, 1, c.Y - 7);
        Write(dc, label, 8, 0.45, 31);
    }

    void Write(DrawingContext dc, string s, double size, double opacity, double y)
    {
        var t = new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI Semibold"), size, new SolidColorBrush(Colors.White) { Opacity = opacity }, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(t, new Point(20 - t.Width / 2, y));
    }
}
