using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Globalization;
namespace Structural.Hosts.Viewport;

public sealed class Scene : Panel
{
    readonly Func<(Structure Model, Result? Output)> snapshot;
    readonly Action<object> select;
    public object? Selected;
    public bool Plan;
    public bool Deform = true;
    double angle = .26, elevation = .59, zoom = 1;
    Vector pan;
    Point start, last;
    readonly List<(Point a, Point b, object item)> hits = [];
    public Scene(Func<(Structure Model, Result? Output)> snapshot, Action<object> pick)
    {
        ClipToBounds = true;
        this.snapshot = snapshot;
        select = pick;
        MouseWheel += (_, e) => { zoom = Math.Clamp(zoom * Math.Pow(1.15, e.Delta / 120.0), .05, 50); InvalidateVisual(); };
        MouseLeftButtonDown += (_, e) => { start = last = e.GetPosition(this); CaptureMouse(); };
        MouseMove += (_, e) =>
        {
            if (!IsMouseCaptured) return;
            var p = e.GetPosition(this); var d = p - last; last = p;
            if (Plan || System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift)) pan += d;
            else { angle += d.X * .01; elevation = Math.Clamp(elevation + d.Y * .01, -1.57, 1.57); }
            InvalidateVisual();
        };
        MouseLeftButtonUp += (_, e) =>
        {
            ReleaseMouseCapture(); var p = e.GetPosition(this);
            if ((p - start).Length > 4) return;
            foreach (var (a, b, item) in hits.AsEnumerable().Reverse())
            {
                var v = b - a;
                if ((p - a - v * Math.Clamp(Vector.Multiply(p - a, v) / Math.Max(v.LengthSquared, 1e-15), 0, 1)).Length < 8) { select(item); break; }
            }
        };
    }
    public void Fit() { zoom = 1; pan = default; InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc); hits.Clear();
        Brush B(string k) => (Brush)FindResource(k);
        var ink = B("Member");
        void Label(Point p, string s, Brush color) => dc.DrawText(new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 13, color, VisualTreeHelper.GetDpi(this).PixelsPerDip), p);
        var (m, output) = snapshot();
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        if (m.Joints.IsEmpty) { Label(center - new Vector(72, 10), "Add a joint to begin", ink); return; }
        Point Project(double x, double y, double z) => Plan ? new(x, -y) : new(x * Math.Cos(angle) + y * Math.Sin(angle), (x * Math.Sin(angle) - y * Math.Cos(angle)) * Math.Sin(elevation) - z * Math.Cos(elevation));
        var pts = m.Joints.ToDictionary(j => j.Id, j => Project(j.X, j.Y, j.Z));
        var bounds = Rect.Empty; foreach (var p in pts.Values) bounds.Union(p);
        double scale = Math.Max(1e-30, Math.Min((ActualWidth - 128) / Math.Max(.001, bounds.Width), (ActualHeight - 142) / Math.Max(.001, bounds.Height))) * zoom;
        Point Screen(Point p) => center + pan + (p - new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2)) * scale;
        var faint = ink.Clone(); faint.Opacity = .22;
        for (int i = -5; i <= 5; i++)
        {
            double step = Math.Max(.01, Math.Max(bounds.Width, bounds.Height) / 7);
            dc.DrawLine(new(faint, 1), Screen(Project(i * step, -5 * step, 0)), Screen(Project(i * step, 5 * step, 0)));
            dc.DrawLine(new(faint, 1), Screen(Project(-5 * step, i * step, 0)), Screen(Project(5 * step, i * step, 0)));
        }
        foreach (var b in m.Bars)
        {
            var a = Screen(pts[b.I]); var end = Screen(pts[b.J]); hits.Add((a, end, b));
            var brush = Equals(Selected, b) ? B("Selected") : ink;
            dc.DrawLine(new(brush, 4), a, end); Label(a + (end - a) * .5 + new Vector(0, -24), "B" + b.Id, brush);
        }
        if (Deform && output is { } result && result.Displacement.Max(Math.Abs) > 0)
        {
            double factor = 38 / (scale * result.Displacement.Max(Math.Abs));
            var deflected = m.Joints.Select((j, i) => (j.Id, p: Screen(pts[j.Id] + (Vector)Project(result.Displacement[3 * i], result.Displacement[3 * i + 1], result.Displacement[3 * i + 2]) * factor))).ToDictionary(x => x.Id, x => x.p);
            var line = new Pen(B("Selected"), 1.8) { DashStyle = DashStyles.Dash };
            foreach (var b in m.Bars) dc.DrawLine(line, deflected[b.I], deflected[b.J]);
            Label(new(16, ActualHeight - 32), $"Deformed   x {factor:G4}   /   dashed", B("Selected"));
        }
        foreach (var j in m.Joints)
        {
            var p = Screen(pts[j.Id]); hits.Add((p, p, j));
            if (j.UX || j.UY || j.UZ)
            {
                var pen = new Pen(B("Support"), 2);
                dc.DrawLine(pen, p, p + new Vector(-9, 13)); dc.DrawLine(pen, p, p + new Vector(9, 13)); dc.DrawLine(pen, p + new Vector(-10, 13), p + new Vector(10, 13));
            }
            if (j.Fx != 0 || j.Fy != 0 || j.Fz != 0)
            {
                var v = (Vector)Project(j.Fx, j.Fy, j.Fz);
                if (v.Length > 0)
                {
                    v.Normalize(); var side = new Vector(-v.Y, v.X); var pen = new Pen(B("Load"), 2);
                    dc.DrawLine(pen, p - v * 52, p - v * 8);
                    foreach (int sign in new[] { -1, 1 }) dc.DrawLine(pen, p - v * 8, p - v * 18 + side * 5 * sign);
                }
                Label(p + new Vector(15, -32), $"({j.Fx:G4}, {j.Fy:G4}, {j.Fz:G4}) N", B("Load"));
            }
            dc.DrawEllipse(Equals(Selected, j) ? B("Selected") : ink, new(Background, 1), p, 6, 6);
            Label(p + new Vector(10, 2), "J" + j.Id, ink);
        }
        Label(new(16, 12), Plan ? "XY    /    PLAN" : "XYZ    /    ORBIT", ink);
    }
}
