using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

namespace Aster;

sealed class ControlPanel : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

    const string Styles = """
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <Style TargetType="CheckBox">
    <Setter Property="Foreground" Value="#EEE"/><Setter Property="Margin" Value="0,7"/><Setter Property="Cursor" Value="Hand"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
      <DockPanel Background="Transparent">
        <Border x:Name="t" DockPanel.Dock="Right" Width="42" Height="22" CornerRadius="11" Background="#3A3A42">
          <Ellipse x:Name="k" Width="16" Height="16" Fill="White" HorizontalAlignment="Left" Margin="3,0"/>
        </Border>
        <ContentPresenter VerticalAlignment="Center"/>
      </DockPanel>
      <ControlTemplate.Triggers><Trigger Property="IsChecked" Value="True">
        <Setter TargetName="t" Property="Background" Value="#5E7BFF"/><Setter TargetName="k" Property="HorizontalAlignment" Value="Right"/>
      </Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType="Button">
    <Setter Property="Foreground" Value="#EEE"/><Setter Property="Background" Value="#2B2B33"/><Setter Property="Padding" Value="14,7"/>
    <Setter Property="Margin" Value="0,4,8,4"/><Setter Property="Cursor" Value="Hand"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
      <Border x:Name="b" CornerRadius="8" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}">
        <ContentPresenter HorizontalAlignment="Center"/>
      </Border>
      <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.8"/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType="RadioButton"><Setter Property="Foreground" Value="#EEE"/><Setter Property="Margin" Value="0,4,18,8"/></Style>
</ResourceDictionary>
""";

    readonly Settings cfg;
    readonly Action apply, quit;
    bool loading;

    public ControlPanel(Settings s, Action applyAll, Action exit)
    {
        cfg = s; apply = applyAll; quit = exit;
        Title = "Aster Island";
        Icon = Brand.Logo;
        Width = 520; Height = Math.Min(760, SystemParameters.WorkArea.Height - 40);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(16, 16, 20));
        Foreground = Brushes.White;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13;
        Resources = (ResourceDictionary)XamlReader.Parse(Styles);
        SourceInitialized += (_, _) =>
        {
            int on = 1;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, 4);
        };
        Reload();
    }

    void Commit() { if (!loading) apply(); }

    public void Reload()
    {
        loading = true;
        var page = new StackPanel { Margin = new Thickness(22, 10, 22, 22) };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
        header.Children.Add(new Image { Source = Brand.Logo, Width = 38, Height = 38, Margin = new Thickness(0, 0, 10, 0) });
        header.Children.Add(new TextBlock { Text = "Aster Island", FontSize = 26, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        page.Children.Add(header);

        var island = Card(page, "ISLAND");
        Toggle(island, "Enable island", cfg.IslandEnabled, v => cfg.IslandEnabled = v);
        Toggle(island, "Require a longer hover in fullscreen games and video", cfg.HideOnFullscreen, v => cfg.HideOnFullscreen = v);
        Slide(island, "Size", 0.7, 1.6, 0.05, cfg.Scale, v => $"{v:P0}", v => cfg.Scale = v);
        double half = Math.Round(SystemParameters.PrimaryScreenWidth / 2 - 180);
        Slide(island, "Horizontal position", -half, half, 10, cfg.OffsetX, v => $"{v:+0;-0;0}", v => cfg.OffsetX = v);
        Slide(island, "Distance from top", 0, 400, 2, cfg.OffsetY, v => $"{v:0}", v => cfg.OffsetY = v);
        Note(island, "The island stays visible on the desktop. In apps, hover at the top edge above its position to reveal it. Ctrl+drag to move. Right-click for settings.");
        Note(island, "Launcher apps (up to 5, click to remove):");
        var apps = new WrapPanel();
        foreach (var a in cfg.Apps)
        {
            var item = a;
            Button(apps, $"{item.Name}  ×", () => { cfg.Apps.Remove(item); Commit(); Reload(); });
        }
        if (cfg.Apps.Count < 5) Button(apps, "+ Add app", AddApp);
        island.Children.Add(apps);

        var wall = Card(page, "WALLPAPER");
        Toggle(wall, "Use Aster Island wallpaper", cfg.WallEnabled, v => cfg.WallEnabled = v);
        var choices = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var w in Wallpapers.All)
        {
            var tile = new StackPanel { Margin = new Thickness(0, 0, 10, 8) };
            tile.Children.Add(new Border
            {
                Width = 96, Height = 56, CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(2), BorderBrush = cfg.Wallpaper == w.Id ? Brushes.White : Brushes.Transparent,
                Background = new ImageBrush(Wallpapers.Render(w.Id, 192, 112)),
            });
            tile.Children.Add(new TextBlock { Text = w.Name, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center });
            var id = w.Id;
            var b = new RadioButton { Content = tile, GroupName = "wall", IsChecked = cfg.Wallpaper == id, Cursor = System.Windows.Input.Cursors.Hand };
            b.Template = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='RadioButton'><ContentPresenter/></ControlTemplate>");
            System.Windows.Automation.AutomationProperties.SetName(b, w.Name);
            b.Checked += (_, _) => { if (loading) return; cfg.Wallpaper = id; Commit(); Reload(); };
            choices.Children.Add(b);
        }
        wall.Children.Add(choices);
        Button(wall, "Use my own image\u2026", () => { if (PickImage()) { cfg.Wallpaper = "custom"; Commit(); Reload(); } }).HorizontalAlignment = HorizontalAlignment.Left;
        if (cfg.Wallpaper == "custom")
            Note(wall, File.Exists(cfg.MediaPath) ? "Showing " + Path.GetFileName(cfg.MediaPath) : "Image missing - showing Waves");

        var sys = Card(page, "SYSTEM");
        Toggle(sys, "Start with Windows", Settings.Startup, v =>
        {
            try { Settings.Startup = v; } catch (Exception e) { Settings.Log(e); }
        });
        Note(sys, "Closing this window keeps Aster Island running in the system tray.");
        Button(sys, "Exit Aster Island (restores your wallpaper)", quit).HorizontalAlignment = HorizontalAlignment.Left;

        var offset = (Content as ScrollViewer)?.VerticalOffset ?? 0;
        var scroll = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Content = scroll;
        scroll.ScrollToVerticalOffset(offset);
        loading = false;
    }

    bool PickImage()
    {
        var d = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp" };
        if (d.ShowDialog(this) != true) return false;
        cfg.MediaPath = d.FileName;
        return true;
    }

    void AddApp()
    {
        var d = new OpenFileDialog { Filter = "Apps and shortcuts|*.exe;*.lnk;*.url|All files|*.*", DereferenceLinks = false };
        if (d.ShowDialog(this) != true) return;
        var name = Path.GetFileNameWithoutExtension(d.FileName);
        cfg.Apps.Add(new LaunchItem { Name = name.Length > 10 ? name[..10] : name, Path = d.FileName });
        Commit(); Reload();
    }

    static StackPanel Card(Panel page, string heading)
    {
        var p = new StackPanel();
        p.Children.Add(new TextBlock { Text = heading, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(130, 145, 255)), Margin = new Thickness(0, 0, 0, 6) });
        page.Children.Add(new Border { Child = p, Background = new SolidColorBrush(Color.FromRgb(27, 27, 33)), CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(0, 8, 0, 4) });
        return p;
    }

    static void Note(Panel p, string text) =>
        p.Children.Add(new TextBlock { Text = text, Opacity = 0.55, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 4) });

    static Button Button(Panel p, string text, Action click)
    {
        var b = new Button { Content = text };
        b.Click += (_, _) => click();
        p.Children.Add(b);
        return b;
    }

    void Toggle(Panel p, string text, bool value, Action<bool> set)
    {
        var c = new CheckBox { Content = text, IsChecked = value };
        // Checked/Unchecked, not Click: screen readers toggle without clicking.
        c.Checked += (_, _) => { set(true); Commit(); };
        c.Unchecked += (_, _) => { set(false); Commit(); };
        p.Children.Add(c);
    }

    void Slide(Panel p, string text, double min, double max, double step, double value, Func<double, string> show, Action<double> set)
    {
        var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        var val = new TextBlock { Text = show(value), Opacity = 0.7 };
        DockPanel.SetDock(val, Dock.Right);
        row.Children.Add(val);
        row.Children.Add(new TextBlock { Text = text });
        p.Children.Add(row);
        var s = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, Value = value, Margin = new Thickness(0, 4, 0, 2), IsMoveToPointEnabled = true };
        s.ValueChanged += (_, e) => { val.Text = show(e.NewValue); set(e.NewValue); Commit(); };
        p.Children.Add(s);
    }
}
