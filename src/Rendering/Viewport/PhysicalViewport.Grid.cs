using Structural.Core.Domain;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Structural.Hosts.Viewport;

public sealed partial class PhysicalViewport
{
    private V3? hover;
    public Action<V3>? PlanPick { get; set; }
    public V3? FirstPick { get; set; }
    public bool RectangleDraft { get; set; }

    private void DrawBasePlane(DrawingContext dc, Func<V3, Point> project)
    {
        if (Model.Points.Length < 2) return;
        double xmin = Model.Points.Min(p => p.Position.X);
        double xmax = Model.Points.Max(p => p.Position.X);
        double ymin = Model.Points.Min(p => p.Position.Y);
        double ymax = Model.Points.Max(p => p.Position.Y);
        double z = Model.Points.Min(p => p.Position.Z);
        double span = Math.Max(xmax - xmin, ymax - ymin);
        if (span < 1e-6) return;
        var step = Math.Pow(10, Math.Floor(Math.Log10(span / 24)));
        if (span / step > 96) step *= 5;
        else if (span / step > 48) step *= 2;
        xmin = Math.Floor(xmin / step) * step - step * 3;
        ymin = Math.Floor(ymin / step) * step - step * 3;
        int nx = (int)Math.Ceiling((xmax - xmin) / step) + 3;
        int ny = (int)Math.Ceiling((ymax - ymin) / step) + 3;
        var pen = new Pen(Dark ? Brushes.SkyBlue : Brushes.CornflowerBlue, 0.9);
        dc.PushOpacity(Dark ? .25 : .38);
        for (int i = 0; i <= nx; i++)
        {
            double x = xmin + i * step;
            dc.DrawLine(pen, project(new(x, ymin, z)), project(new(x, ymin + ny * step, z)));
        }
        for (int i = 0; i <= ny; i++)
        {
            double y = ymin + i * step;
            dc.DrawLine(pen, project(new(xmin, y, z)), project(new(xmin + nx * step, y, z)));
        }
        dc.Pop();
    }

    private void DrawGrid(DrawingContext dc, Brush ink, Brush accent)
    {
        var origin = Camera.Screen(default, RenderSize);
        double pitch = Camera.PixelsPerMetre * Camera.GridStep;
        if (!double.IsFinite(pitch) || pitch <= 0) return;
        while (pitch < 12) pitch *= 2;
        var line = new Pen(Dark ? ink : Brushes.SteelBlue, 1);
        dc.PushOpacity(Dark ? 0.12 : 0.19);
        for (double x = origin.X % pitch; x < ActualWidth; x += pitch)
        {
            dc.DrawLine(line, new(x, 0), new(x, ActualHeight));
        }
        for (double y = origin.Y % pitch; y < ActualHeight; y += pitch)
        {
            dc.DrawLine(line, new(0, y), new(ActualWidth, y));
        }
        dc.Pop();
        dc.PushOpacity(0.65);
        dc.DrawLine(new Pen(accent, 1.5), new(0, origin.Y), new(ActualWidth, origin.Y));
        dc.DrawLine(new Pen((Brush)FindResource("Support"), 1.5), new(origin.X, 0), new(origin.X, ActualHeight));
        dc.Pop();
    }

    /// <summary>Grid systems of the model: thin dashed lines with a bubble at one end.</summary>
    private void DrawModelGrids(DrawingContext dc, Func<V3, Point> project, Brush ink)
    {
        if (Model.Definitions.Grids.IsDefaultOrEmpty) return;
        double base0 = Model.Definitions.Stories.Min(s => s.Elevation);
        var pen = new Pen(Brushes.Gray, 0.5) { DashStyle = new([8, 4], 0) };
        foreach (var grid in Model.Definitions.Grids)
        {
            (double Min, double Max) Extent(GridAxis axis)
            {
                var at = grid.Lines.Where(l => l.Axis == axis).Select(l => l.Ordinate).DefaultIfEmpty(0).ToArray();
                double margin = Math.Max(1, (at.Max() - at.Min()) * 0.06);
                return (at.Min() - margin, at.Max() + margin);
            }
            foreach (var line in grid.Lines.Where(l => l.Visible))
            {
                bool x = line.Axis == GridAxis.X;
                var (min, max) = Extent(x ? GridAxis.Y : GridAxis.X);
                var a = project(x ? grid.ToGlobal(line.Ordinate, min, base0) : grid.ToGlobal(min, line.Ordinate, base0));
                var b = project(x ? grid.ToGlobal(line.Ordinate, max, base0) : grid.ToGlobal(max, line.Ordinate, base0));
                dc.DrawLine(pen, a, b);
                var (from, end) = line.BubbleAtEnd ? (a, b) : (b, a);
                var way = end - from;
                if (way.Length < 1) continue;
                way.Normalize();
                var text = new FormattedText(line.Label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, ink,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);
                double radius = Math.Max(10, text.Width / 2 + 4);
                var centre = end + way * radius;
                dc.DrawEllipse(null, new Pen(Brushes.Gray, 0.8), centre, radius, radius);
                dc.DrawText(text, new(centre.X - text.Width / 2, centre.Y - text.Height / 2));
            }
        }
    }

    private void DrawCursor(DrawingContext dc, Brush accent, Brush ink)
    {
        void Text(string value, Point position)
        {
            var text = new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI Semibold"), 12, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, position);
        }
        var origin = Camera.Screen(default, RenderSize);
        Text("X", new(ActualWidth - 22, origin.Y + 5));
        Text("Y", new(origin.X + 6, 12));
        Text("0", origin + new Vector(6, 5));
        if (PlanPick == null) return;
        var start = Camera.Screen(FirstPick ?? default, RenderSize);
        if (FirstPick.HasValue) dc.DrawEllipse(accent, null, start, 5, 5);
        if (hover is not { } point) return;
        var end = Camera.Screen(point, RenderSize);
        var pen = new Pen(accent, 2);
        if (FirstPick.HasValue)
        {
            pen.DashStyle = DashStyles.Dash;
            if (RectangleDraft) dc.DrawRectangle(null, pen, new Rect(start, end));
            else dc.DrawLine(pen, start, end);
        }
        dc.DrawEllipse(null, new Pen(accent, 2), end, 6, 6);
        Text($"X {point.X:G6}    Y {point.Y:G6} m", new(18, ActualHeight - 32));
    }
}
