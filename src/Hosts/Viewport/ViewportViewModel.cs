using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Windows;

namespace Structural.Hosts.Viewport;

public sealed record SelectionChanged(ObjectId Id);

public sealed class ViewportViewModel
{
    public bool Plan { get; set; }
    public double Angle { get; private set; } = 0.52;
    public double Elevation { get; private set; } = 0.43;
    public Vector Pan { get; private set; }
    public double Zoom { get; private set; } = 1;

    public void Fit()
    {
        Pan = default;
        Zoom = 1;
    }

    public void Drag(Vector delta, bool pan)
    {
        if (pan || Plan)
        {
            Pan += delta;
            return;
        }
        Angle += delta.X * 0.01;
        Elevation += delta.Y * 0.01;
    }

    public void Wheel(int delta)
    {
        var proposed = Zoom * Math.Pow(1.15, delta / 120d);
        if (proposed is >= 0.05 and <= 50)
        {
            Zoom = proposed;
        }
    }

    public Dictionary<ObjectId, Point> Project(PhysicalModel model, Size size)
    {
        Point ProjectPoint(V3 point) => Plan ? new(point.X, -point.Y) : new(
            point.X * Math.Cos(Angle) + point.Y * Math.Sin(Angle),
            (point.X * Math.Sin(Angle) - point.Y * Math.Cos(Angle)) * Math.Sin(Elevation) - point.Z * Math.Cos(Elevation));
        var points = model.Points.ToDictionary(p => p.Id, p => ProjectPoint(p.Position));
        if (points.Count == 0)
        {
            return points;
        }
        var bounds = Rect.Empty;
        foreach (var p in points.Values)
        {
            bounds.Union(p);
        }
        var center = new Point(size.Width / 2, size.Height / 2) + Pan;
        var origin = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
        double scale = Zoom * Math.Min(Math.Max(1, size.Width - 128) / Math.Max(0.001, bounds.Width),
            Math.Max(1, size.Height - 120) / Math.Max(0.001, bounds.Height));
        return points.ToDictionary(p => p.Key, p => center + (p.Value - origin) * scale);
    }
}
