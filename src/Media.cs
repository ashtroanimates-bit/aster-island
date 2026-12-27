using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace Ashtro;

/// <summary>Event-driven view of the Windows "now playing" session (Spotify, browsers, etc.).</summary>
sealed class Media
{
    public string Title, Artist;
    public bool Playing;
    public BitmapImage Art;
    public event Action Changed;

    readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    Manager manager;
    Session session;

    public async void Start()
    {
        try
        {
            manager = await Manager.RequestAsync();
            manager.CurrentSessionChanged += (_, _) => ui.BeginInvoke(Attach);
            Attach();
        }
        catch (Exception e) { Settings.Log(e); }
    }

    void Attach()
    {
        if (session != null)
        {
            session.MediaPropertiesChanged -= OnProps;
            session.PlaybackInfoChanged -= OnPlayback;
        }
        session = manager.GetCurrentSession();
        if (session != null)
        {
            session.MediaPropertiesChanged += OnProps;
            session.PlaybackInfoChanged += OnPlayback;
        }
        Refresh();
    }

    void OnProps(Session s, MediaPropertiesChangedEventArgs e) => ui.BeginInvoke(Refresh);
    void OnPlayback(Session s, PlaybackInfoChangedEventArgs e) => ui.BeginInvoke(Refresh);

    async void Refresh()
    {
        try
        {
            var s = session;
            if (s == null) { Title = Artist = null; Art = null; Playing = false; Changed?.Invoke(); return; }
            Playing = s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var p = await s.TryGetMediaPropertiesAsync();
            var art = await LoadArt(p?.Thumbnail);
            if (s != session) return;
            Title = p?.Title; Artist = p?.Artist; Art = art; // p is null while a player is closing
            Changed?.Invoke();
        }
        catch (Exception e) { Settings.Log(e); }
    }

    static async Task<BitmapImage> LoadArt(IRandomAccessStreamReference r)
    {
        if (r == null) return null;
        try
        {
            using var ras = await r.OpenReadAsync();
            var bytes = new byte[ras.Size];
            await ras.ReadAsync(bytes.AsBuffer(), (uint)ras.Size, InputStreamOptions.None);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.DecodePixelWidth = 160;
            img.StreamSource = new MemoryStream(bytes);
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch { return null; }
    }

    public (TimeSpan Position, TimeSpan Length) Timeline()
    {
        try
        {
            var t = session?.GetTimelineProperties();
            if (t == null) return default;
            var length = t.EndTime - t.StartTime;
            var pos = t.Position - t.StartTime;
            if (Playing && t.LastUpdatedTime.Year > 2000) pos += DateTimeOffset.Now - t.LastUpdatedTime;
            return (TimeSpan.FromTicks(Math.Clamp(pos.Ticks, 0, Math.Max(0, length.Ticks))), length);
        }
        catch { return default; }
    }

    public async void Toggle() { try { if (session != null) await session.TryTogglePlayPauseAsync(); } catch { } }
    public async void Next() { try { if (session != null) await session.TrySkipNextAsync(); } catch { } }
    public async void Prev() { try { if (session != null) await session.TrySkipPreviousAsync(); } catch { } }
}
