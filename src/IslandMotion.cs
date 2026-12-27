using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Ashtro;

enum IslandMode { Hidden, Compact, Expanded }

sealed partial class Island
{
    readonly TranslateTransform travel = new();
    readonly Path neck = new() { IsHitTestVisible = false };
    readonly HoverState pointer = new();
    IslandPose pose, startPose, endPose;
    long started;
    double duration;
    bool desktop;
    double HomeTop => Math.Clamp(cfg.OffsetY, 0, Math.Max(0, SystemParameters.PrimaryScreenHeight - EH * cfg.Scale));
    public bool Fullscreen { get; set; }

    internal sealed class HoverState
    {
        public IslandMode Target { get; private set; }
        long? leftAt, edgeAt;

        public void Reset()
        {
            Target = IslandMode.Hidden;
            leftAt = edgeAt = null;
        }

        // x is relative to the saved island center. y is measured from the screen edge.
        public IslandMode Sample(long now, bool home, bool fullscreenGuard, double x, double y, double top)
        {
            var edge = Math.Abs(x) <= CW / 2 && y >= 0 && y < 7;
            if (edge) edgeAt ??= now;
            else edgeAt = null;
            var compactHit = Target == IslandMode.Compact && Math.Abs(x) <= CW / 2
                             && y >= top && y <= top + CH;
            // Bridge the gap above the panel so the pointer can follow the falling drop.
            var overPanel = Target == IslandMode.Expanded && Math.Abs(x) <= EW / 2 + 5
                            && y >= 0 && y <= top + EH + 5;
            if ((edge && (!fullscreenGuard || now - edgeAt >= 320)) || compactHit || overPanel)
            {
                leftAt = null;
                return Target = IslandMode.Expanded;
            }
            if (Target == IslandMode.Expanded)
            {
                leftAt ??= now;
                if (now - leftAt < 260) return Target;
            }
            return Target = home ? IslandMode.Compact : IslandMode.Hidden;
        }
    }

    void CheckHover()
    {
        if (dragging || !Native.GetCursorPos(out var cursor)) return;
        desktop = Native.DesktopActive(desktop);
        var p = PointFromScreen(new Point(cursor.X, cursor.Y));
        var previous = pointer.Target;
        var next = pointer.Sample(Environment.TickCount64, desktop, Fullscreen && cfg.HideOnFullscreen,
                                  (p.X - Width / 2) / cfg.Scale, p.Y / cfg.Scale, HomeTop / cfg.Scale);
        if (previous == next) return;
        open = next == IslandMode.Expanded;
        SyncBars(next != IslandMode.Hidden);
        if (next == IslandMode.Hidden) tick.Stop();
        else { Update(); tick.Start(); }
        CompositionTarget.Rendering -= Animate;
        startPose = pose;
        endPose = IslandPose.For(next, HomeTop / cfg.Scale);
        if (!SystemParameters.ClientAreaAnimation)
        {
            Paint(endPose);
            return;
        }
        started = Environment.TickCount64;
        duration = next == IslandMode.Hidden ? 260 : startPose.Bottom <= 0 ? 560 : open ? 425 : 310;
        CompositionTarget.Rendering += Animate;
    }

    void ResetMotion()
    {
        CompositionTarget.Rendering -= Animate;
        tick.Stop();
        pointer.Reset();
        open = false;
        SyncBars(false);
        Paint(IslandPose.Hidden);
    }

    void Animate(object sender, EventArgs e)
    {
        double t = (Environment.TickCount64 - started) / duration;
        Paint(startPose.To(endPose, t));
        if (t >= 1) CompositionTarget.Rendering -= Animate;
    }

    // Shapes and translation are in unscaled logical pixels. The window itself never
    // moves during a transition, so transparent areas remain click-through.
    internal readonly record struct IslandPose(double Width, double Height, double Top, double Radius,
                                                double Neck, double Small, double Large)
    {
        public double Bottom => Top + Height;
        public static readonly IslandPose Hidden = new(26, 26, -60, 13, 0, 0, 0);
        public static IslandPose For(IslandMode mode, double top) => mode switch
        {
            IslandMode.Compact => new(CW, CH, top, CH / 2, 0, 1, 0),
            IslandMode.Expanded => new(EW, EH, top, 42, 0, 0, 1),
            _ => Hidden
        };

        static double Ease(double t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }

        IslandPose Mix(IslandPose b, double t) => new(
            Width + (b.Width - Width) * t, Height + (b.Height - Height) * t,
            Top + (b.Top - Top) * t, Radius + (b.Radius - Radius) * t, Neck + (b.Neck - Neck) * t,
            Small + (b.Small - Small) * t, Large + (b.Large - Large) * t);

        public IslandPose To(IslandPose end, double t)
        {
            if (t <= 0) return this;
            if (t >= 1) return end;
            if (end == Hidden)
            {
                var fade = 1 - Ease(t * 2.4);
                return Mix(end, Ease(t)) with { Small = Small * fade, Large = Large * fade };
            }
            if (Bottom <= 0 || Neck > 0)
            {
                // Form a bead at the edge, pinch its neck, then spread into the island.
                var bead = new IslandPose(36, 43, 9, 21, 1, 0, 0);
                var drop = new IslandPose(62, 64, 21 + end.Top * .3, 32, 0, 0, 0);
                if (t < .22) return Mix(bead, 1 - Math.Pow(1 - t / .22, 1.8));
                if (t < .40) return bead.Mix(drop, Ease((t - .22) / .18));
                return drop.Settle(end, (t - .40) / .60);
            }
            if (Small > .9 && end.Large == 1)
            {
                var bulge = new IslandPose(CW * .90, CH + 22, Top + 4, 30, 0, 0, 0);
                if (t < .25) return Mix(bulge, Ease(t * 4));
                return bulge.Settle(end, (t - .25) / .75);
            }
            return Settle(end, t);
        }

        IslandPose Settle(IslandPose end, double t)
        {
            double spring = 1 + (t - 1) * (t - 1) * (2.3 * (t - 1) + 1.3);
            var body = Mix(end, end.Large == 1 || Width < CW ? spring : Ease(t));
            double show = Ease((t - .39) / .5), hide = Ease(t / .23);
            return body with
            {
                Top = Top + (end.Top - Top) * Ease(t),
                Small = Small + (end.Small - Small) * (end.Small > 0 ? show : hide),
                Large = Large + (end.Large - Large) * (end.Large > 0 ? show : hide)
            };
        }
    }

    void Paint(IslandPose frame)
    {
        pose = frame;
        pill.Width = frame.Width;
        pill.Height = frame.Height;
        pill.CornerRadius = new CornerRadius(Math.Min(frame.Radius, frame.Height / 2));
        travel.Y = frame.Top * cfg.Scale;
        compact.Opacity = frame.Small;
        compact.Visibility = frame.Small > 0 ? Visibility.Visible : Visibility.Hidden;
        expanded.Opacity = frame.Large;
        expanded.Visibility = frame.Large > 0 ? Visibility.Visible : Visibility.Hidden;
        expanded.IsHitTestVisible = frame.Large > .9;
        neck.Data = frame.Neck > .12 ? MakeNeck(frame) : null;
    }

    Geometry MakeNeck(IslandPose frame)
    {
        var geometry = new StreamGeometry();
        var x = Width / 2;
        var w = frame.Neck * 32 * cfg.Scale;
        var y = Math.Max(0, frame.Top + frame.Height / 2) * cfg.Scale;
        using var path = geometry.Open();
        path.BeginFigure(new Point(x - w, 0), true, true);
        path.BezierTo(new Point(x, 4), new Point(x - w * .14, y * .5), new Point(x - w * .48, y), true, true);
        path.LineTo(new Point(x + w * .48, y), true, true);
        path.BezierTo(new Point(x + w * .14, y * .5), new Point(x, 4), new Point(x + w, 0), true, true);
        return geometry;
    }
}
