using System;
using System.Drawing;
using System.IO;
using System.Windows.Media.Imaging;

namespace Ashtro;

static class Brand
{
    static Stream OpenIcon() => typeof(Brand).Assembly.GetManifestResourceStream("Ashtro.ico")
        ?? throw new InvalidOperationException("Missing Ashtro.ico resource");

    public static Icon TrayIcon()
    {
        using var stream = OpenIcon();
        using var icon = new Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }

    public static readonly BitmapSource Logo = LoadLogo();

    static BitmapSource LoadLogo()
    {
        using var stream = OpenIcon();
        var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var image = decoder.Frames[^1];
        image.Freeze();
        return image;
    }
}
