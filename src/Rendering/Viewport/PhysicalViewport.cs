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
    private PhysicalModel model = null!;
    public ViewportDisplay Display { get; } = new();
    private ObjectColors? colors;

    public PhysicalModel Model
    {
        get => model;
        set
        {
            model = value;
            colors = null;
        }
    }

    public ColorMode ColorBy { get => Display.ColorBy; set => Display.ColorBy = value; }
    public ViewportViewModel Camera { get; } = new();
    public ObjectId? Selected { get; private set; }
    public void ShowInspection(ObjectId? id) => Selected = id;
    public SelectionService Selection { get; }
    private Rect? window;
    public bool Dark { get; private set; }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        InvalidateVisual();
    }

    public Action<ObjectId>? Inspect { get; set; }
    public StoryId? Level { get => Display.Level; set => Display.Level = value; }
    public bool ShowJoints { get => Display.ShowJoints; set => Display.ShowJoints = value; }
    public bool ShowGrid { get => Display.ShowGrid; set => Display.ShowGrid = value; }
    public bool ShowDimensions { get => Display.ShowDimensions; set => Display.ShowDimensions = value; }
    public IReadOnlyDictionary<ObjectId, double> FrameLengths { get; set; } = new Dictionary<ObjectId, double>();
    public Action<ObjectId>? PickCorner { get; set; }
    public List<ObjectId> Draft { get; } = [];

    public void ClearDraft()
    {
        PickCorner = null;
        Draft.Clear();
        InvalidateVisual();
    }

    private void DisplayChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ColorBy)) colors = null;
        InvalidateVisual();
    }

    public void Detach()
    {
        Display.PropertyChanged -= DisplayChanged;
        Selection.Changed -= InvalidateVisual;
        messenger.UnregisterAll(this);
    }

    public PhysicalViewport(PhysicalModel model, IMessenger bus, bool dark, SelectionService? selection = null)
    {
        Model = model;
        messenger = bus;
        Dark = dark;
        Selection = selection ?? new(bus);
        Display.PropertyChanged += DisplayChanged;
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
        var foreground = Resource("Ink");
        var accent = Resource("Selected");
        colors ??= new(Model, ColorBy);
        // One pen and one fill for each colour. Widths are screen pixels and do not grow with zoom.
        var inks = new Dictionary<Color, (Brush Brush, Pen Line, Pen Edge, Pen Dashed)>();
        (Brush Brush, Pen Line, Pen Edge, Pen Dashed) Ink(ObjectId id)
        {
            var color = colors[id];
            if (inks.TryGetValue(color, out var ready)) return ready;
            // Dark backgrounds need lighter lines.
            var shown = Dark ? Color.FromRgb((byte)((color.R + 255) / 2), (byte)((color.G + 255) / 2), (byte)((color.B + 255) / 2)) : color;
            var brush = new SolidColorBrush(shown);
            return inks[color] = (brush, new(brush, 1.2), new(brush, 0.6), new(brush, 0.6) { DashStyle = new([6, 4], 0) });
        }
        var membranes = Model.Definitions.ShellSections.Where(s => s.Modeling == ShellModelingType.Membrane).Select(s => s.Id).ToHashSet();
        var highlights = new List<Geometry>();
        var chosen = Selection.Ids.ToHashSet();
        var selected = new Pen(accent, 2.4) { DashStyle = new([4, 2], 0) };
        var surface = Resource("Pane");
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
        if (ShowGrid) DrawModelGrids(dc, project, foreground);
        var level = Camera.Plan ? Level : null;
        var joints = level == null ? null : Model.Points.Where(p => p.Story == level).Select(p => p.Id).ToHashSet();
        bool Visible(IStructuralObject item) => level == null || item.Story == level;
        var columns = new List<(ObjectId Id, RectangleGeometry Shape)>();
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
            bool opening = area.Role == AreaRole.Opening;
            var ink = Ink(area.Id);
            var fill = (picked ? accent : ink.Brush).Clone();
            fill.Opacity = picked ? 0.3 : opening ? 0 : wall ? .25 : Dense ? .08 : .14;
            dc.DrawGeometry(fill, !wall && membranes.Contains(area.Section) ? ink.Dashed : ink.Edge, shape);
            if (opening && area.Corners.Length == 4)
            {
                dc.DrawLine(ink.Edge, points[area.Corners[0]], points[area.Corners[2]]);
                dc.DrawLine(ink.Edge, points[area.Corners[1]], points[area.Corners[3]]);
            }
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
                columns.Add((frame.Id, new RectangleGeometry(new Rect(a.X - 3, a.Y - 3, 6, 6))));
                continue;
            }
            var line = new LineGeometry(a, b);
            dc.DrawGeometry(null, Ink(frame.Id).Line, line);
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
            dc.DrawGeometry(chosen.Contains(column.Id) ? accent : Ink(column.Id).Brush, null, column.Shape);
            hits.Add((column.Id, column.Shape));
        }
        foreach (var highlight in highlights) dc.DrawGeometry(null, selected, highlight);
        var guide = new Pen(accent, 2) { DashStyle = DashStyles.Dash };
        for (int i = 1; i < Draft.Count; i++)
        {
            dc.DrawLine(guide, points[Draft[i - 1]], points[Draft[i]]);
        }
        // The plan view looks along Z, so its vertical link points down the screen at an angle.
        var origin = project(new(0, 0, 0));
        var ways = new[] { new V3(-1, 0, 0), new V3(0, -1, 0), new V3(0, 0, -1) }.Select(axis =>
        {
            var way = project(axis) - origin;
            if (way.Length < 1e-6) return new Vector(0.7, 0.7);
            way.Normalize();
            return way;
        }).ToArray();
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
            double radius = active ? 4 : Dense ? 1 : 1.8;
            var joint = new EllipseGeometry(center, radius, radius);
            dc.DrawGeometry(active ? surface : foreground, active ? new Pen(accent, 1.8) : null, joint);
            hits.Add((point.Id, joint));
            if (point.Restraints != Restraint.Free)
            {
                SupportSymbol.Draw(dc, center, point.Restraints, ways, 2, Dense ? 8 : 15, foreground, Dense ? 1.6 : 3);
            }
            if (active || Model.Points.Length <= 24)
            {
                Label(point.Label, center + new Vector(9, -17), active ? accent : foreground);
            }
        }
        if (ColorBy != ColorMode.ObjectType)
        {
            var shownColors = colors.Legend.Take(18).ToArray();
            for (int i = 0; i < shownColors.Length; i++)
            {
                dc.DrawRectangle(new SolidColorBrush(shownColors[i].Ink), null, new Rect(20, 44 + i * 18, 10, 10));
                Label(shownColors[i].Name, new(36, 40 + i * 18), foreground, 11);
            }
            if (colors.Legend.Count > 18) Label($"and {colors.Legend.Count - 18} more", new(36, 40 + 18 * 18), foreground, 11);
        }
        if (window is { } choosing) dc.DrawRectangle(null, guide, choosing);
        Label(Camera.Plan ? $"XY   /   PLAN    {(level is { } shown ? Model.Definitions.NameOf(shown) : "")}" : "XYZ   /   ORTHOGRAPHIC", new(18, 15), foreground);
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
