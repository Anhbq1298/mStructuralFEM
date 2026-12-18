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

    private void DrawGrid(DrawingContext dc, Brush ink, Brush accent)
    {
        var origin = Camera.Screen(default, RenderSize);
        double pitch = Camera.PixelsPerMetre * Camera.GridStep;
        if (!double.IsFinite(pitch) || pitch <= 0) return;
        while (pitch < 12) pitch *= 2;
        var line = new Pen(ink, 1);
        dc.PushOpacity(0.12);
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
