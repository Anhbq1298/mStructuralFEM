using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using CommunityToolkit.Mvvm.Messaging;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Structural.Hosts.Viewport;

public sealed partial class PhysicalViewport : FrameworkElement
{
    private readonly IMessenger messenger;
    private readonly List<(ObjectId Id, Geometry Shape)> hits = [];
    private Point start;
    private Point last;
    public PhysicalModel Model { get; set; }
    public ViewportViewModel Camera { get; } = new();
    public ObjectId? Selected { get; private set; }
    public SelectionService Selection { get; }
    private Rect? window;
    public bool Dark { get; }
    public Action<ObjectId>? Inspect { get; set; }
    public StoryId? Level { get; set; }
    public bool ShowJoints { get; set; } = true;
    public bool ShowGrid { get; set; } = true;
    public bool ShowDimensions { get; set; }
    public IReadOnlyDictionary<ObjectId, double> FrameLengths { get; set; } = new Dictionary<ObjectId, double>();
    public Action<ObjectId>? PickCorner { get; set; }
    public List<ObjectId> Draft { get; } = [];

    public void ClearDraft()
    {
        PickCorner = null;
        Draft.Clear();
        InvalidateVisual();
    }

    public PhysicalViewport(PhysicalModel model, IMessenger bus, bool dark)
    {
        Model = model;
        messenger = bus;
        Dark = dark;
        Selection = new(bus);
        Selection.Changed += InvalidateVisual;
        ClipToBounds = true;
        Focusable = true;
        bus.Register<PhysicalViewport, SelectionChanged>(this, static (view, message) =>
        {
            view.Selected = message.Id;
            view.InvalidateVisual();
        });
        MouseRightButtonUp += (_, e) =>
        {
            var point = e.GetPosition(this);
            var stroke = new Pen(Brushes.Black, 9);
            foreach (var hit in hits.AsEnumerable().Reverse())
            {
                if (hit.Shape is LineGeometry or RectangleGeometry &&
                    (hit.Shape.StrokeContains(stroke, point) || hit.Shape.FillContains(point)))
                {
                    Inspect?.Invoke(hit.Id);
                    e.Handled = true;
                    return;
                }
            }
        };
        MouseWheel += (_, e) =>
        {
            Camera.Wheel(e.Delta);
            InvalidateVisual();
        };
        MouseMove += (_, e) =>
        {
            if (PlanPick != null && !IsMouseCaptured)
            {
                hover = Camera.Snap(e.GetPosition(this), RenderSize);
                InvalidateVisual();
            }
        };
        MouseLeave += (_, _) =>
        {
            hover = null;
            InvalidateVisual();
        };
        MouseLeftButtonDown += (_, e) =>
        {
            start = e.GetPosition(this);
            last = start;
            CaptureMouse();
        };
        MouseMove += (_, e) =>
        {
            if (!IsMouseCaptured)
            {
                return;
            }
            var p = e.GetPosition(this);
            if (Choosing)
            {
                window = new(start, p);
                InvalidateVisual();
            }
            else if ((p - start).Length >= 4)
            {
                Camera.Drag(p - last, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                InvalidateVisual();
            }
            last = p;
        };
        MouseLeftButtonUp += (_, e) =>
        {
            ReleaseMouseCapture();
            var p = e.GetPosition(this);
            bool moved = (p - start).Length >= 4;
            if (window is { } box && moved) Selection.Add(InWindow(box, p.X < start.X));
            window = null;
            if (!moved) Pick(p, Choosing);
            InvalidateVisual();
        };
    }

    // Ctrl extends the selection, unless a drawing or corner pick is running.
    private bool Choosing => Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && PlanPick == null && PickCorner == null;

    // Dragging right takes objects wholly inside the window. Dragging left also takes those it touches.
    internal IEnumerable<ObjectId> InWindow(Rect box, bool crossing)
    {
        var area = new RectangleGeometry(box);
        return hits.Where(hit => crossing
            ? area.FillContainsWithDetail(hit.Shape) != IntersectionDetail.Empty || hit.Shape is LineGeometry line &&
                area.StrokeContainsWithDetail(new Pen(Brushes.Black, 1), line) != IntersectionDetail.Empty ||
                hit.Shape is LineGeometry && hit.Shape.StrokeContainsWithDetail(new Pen(Brushes.Black, 1), area) != IntersectionDetail.Empty
            : box.Contains(hit.Shape.Bounds)).Select(hit => hit.Id).ToArray();
    }

    public void Pick(Point point, bool extend = false)
    {
        if (Camera.Plan && PlanPick != null)
        {
            PlanPick(Camera.Snap(point, RenderSize));
            return;
        }
        var pointPen = new Pen(Brushes.Black, Dense ? 3 : 10);
        var edgePen = new Pen(Brushes.Black, Dense ? 5 : 10);
        foreach (var hit in hits.AsEnumerable().Reverse())
        {
            if (hit.Shape.FillContains(point) || hit.Shape.StrokeContains(hit.Shape is EllipseGeometry ? pointPen : edgePen, point))
            {
                if (PickCorner != null)
                {
                    if (hit.Shape is EllipseGeometry)
                    {
                        PickCorner(hit.Id);
                    }
                    return;
                }
                if (extend) Selection.Toggle(hit.Id);
                else messenger.Send(new SelectionChanged(hit.Id));
                return;
            }
        }
    }

    private bool Dense => Model.Imported != null && Model.Points.Length > 500;

    protected override void OnRender(DrawingContext dc)
    {
        hits.Clear();
        Brush Resource(string key) => (Brush)FindResource(key);
        var foreground = Resource(Dark ? "EditorLight" : "EditorInk");
        var accent = Resource(Dark ? "EditorHighlight" : "Accent");
        var pen = new Pen(Dark ? Brushes.LightSteelBlue : Brushes.DarkSlateBlue, Dense ? 1.7 : 3);
        var shellPen = new Pen(Resource("Member"), Dense ? .65 : 1.5);
        var wallPen = new Pen(Resource("Load"), Dense ? 1.15 : 2);
        var highlights = new List<Geometry>();
        var chosen = Selection.Ids.ToHashSet();
        var selected = new Pen(accent, 6);
        var surface = Dark ? Resource("Night") : Brushes.White;
        dc.DrawRectangle(surface, null, new Rect(RenderSize));
        var points = Camera.Project(Model, RenderSize, out var project);
        if (!Camera.Plan && ShowGrid) DrawBasePlane(dc, project);
        void Label(string text, Point point, Brush ink, double size = 12)
        {
            var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI Semibold"), size, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(formatted, point);
        }
        if (Camera.Plan && Camera.GridEnabled && ShowGrid) DrawGrid(dc, foreground, accent);
        var level = Camera.Plan ? Level : null;
        var joints = level == null ? null : Model.Points.Where(p => p.Story == level).Select(p => p.Id).ToHashSet();
        bool Visible(IStructuralObject item) => level == null || item.Story == level;
        var columns = new List<(ObjectId Id, RectangleGeometry Shape)>();
        if (Camera.Plan)
        {
            pen = new Pen(Dark ? Brushes.LightSteelBlue : new SolidColorBrush(Color.FromRgb(87, 111, 172)), 5);
        }
        foreach (var area in Model.Areas)
        {
            if (!Visible(area) && !(area.IsWall && area.Corners.Any(joints!.Contains))) continue;
            var shape = new StreamGeometry();
            using (var geometry = shape.Open())
            {
                geometry.BeginFigure(points[area.Corners.First()], true, true);
                geometry.PolyLineTo(area.Corners.Skip(1).Select(id => points[id]).ToArray(), true, true);
            }
            shape.Freeze();
            var wall = area.IsWall;
            bool picked = chosen.Contains(area.Id);
            var fill = (picked ? accent : Resource(wall ? "Load" : "Member")).Clone();
            if (Camera.Plan && !wall && !picked) fill = Brushes.Gray.Clone();
            fill.Opacity = picked ? 0.5 : wall ? .35 : Camera.Plan ? .18 : Dense ? .10 : .20;
            dc.DrawGeometry(fill, wall ? wallPen : shellPen, shape);
            if (picked) highlights.Add(shape);
            hits.Add((area.Id, shape));
        }
        foreach (var frame in Model.Frames)
        {
            var a = points[frame.I];
            var b = points[frame.J];
            if (!Visible(frame) && !joints!.Contains(frame.I) && !joints.Contains(frame.J)) continue;
            if (Camera.Plan && (a - b).Length < 0.001)
            {
                columns.Add((frame.Id, new RectangleGeometry(new Rect(a.X - 4, a.Y - 4, 8, 8))));
                continue;
            }
            var line = new LineGeometry(a, b);
            dc.DrawGeometry(null, pen, line);
            if (chosen.Contains(frame.Id)) highlights.Add(line);
            hits.Add((frame.Id, line));
            if (Camera.Plan && ShowDimensions && (b - a).Length > 60 && FrameLengths.TryGetValue(frame.Id, out var length))
            {
                var delta = b - a;
                var angle = Math.Atan2(delta.Y, delta.X) * 180 / Math.PI;
                if (angle > 90 || angle < -90) angle += 180;
                var midpoint = a + delta * .5;
                dc.PushTransform(new RotateTransform(angle, midpoint.X, midpoint.Y));
                Label($"{length:0.###} m", midpoint + new Vector(-15, -19), foreground, 11);
                dc.Pop();
            }
        }
        foreach (var column in columns)
        {
            dc.DrawGeometry(chosen.Contains(column.Id) ? accent : Resource("Load"), null, column.Shape);
            hits.Add((column.Id, column.Shape));
        }
        foreach (var highlight in highlights) dc.DrawGeometry(null, selected, highlight);
        var guide = new Pen(accent, 2) { DashStyle = DashStyles.Dash };
        for (int i = 1; i < Draft.Count; i++)
        {
            dc.DrawLine(guide, points[Draft[i - 1]], points[Draft[i]]);
        }
        foreach (var point in Model.Points)
        {
            if (!Visible(point)) continue;
            var center = points[point.Id];
            int corner = Draft.IndexOf(point.Id);
            bool active = corner >= 0 || chosen.Contains(point.Id);
            if (corner >= 0)
            {
                Label((corner + 1).ToString(CultureInfo.CurrentCulture), center + new Vector(-20, -20), accent, 15);
            }
            if (!ShowJoints && !active && PickCorner == null) continue;
            if (Dense && !active && point.Label.StartsWith("mesh-", StringComparison.Ordinal)) continue;
            double radius = active ? 7 : Dense ? 1.1 : 4;
            var joint = new EllipseGeometry(center, radius, radius);
            dc.DrawGeometry(active ? accent : foreground, Dense && !active ? null : new Pen(surface, 1), joint);
            hits.Add((point.Id, joint));
            if (point.Restraints != Restraint.Free)
            {
                double tick = Dense ? 3 : 8;
                dc.DrawLine(new Pen(Resource("Support"), Dense ? 2 : 3),
                    center + new Vector(-tick, tick), center + new Vector(tick, tick));
            }
            if (active || Model.Points.Length <= 24)
            {
                Label(point.Label, center + new Vector(9, -17), active ? accent : foreground);
            }
        }
        if (window is { } choosing) dc.DrawRectangle(null, guide, choosing);
        Label(Camera.Plan ? $"XY   /   PLAN    {level?.Value}" : "XYZ   /   ORTHOGRAPHIC", new(18, 15), foreground);
        if (Camera.Plan && Camera.GridEnabled)
        {
            DrawCursor(dc, accent, foreground);
        }
        else if (points.Count == 0)
        {
            Label("Add a point to start the model", new(24, 72), foreground, 16);
        }
    }
}
