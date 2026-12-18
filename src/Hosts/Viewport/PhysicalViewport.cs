using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using CommunityToolkit.Mvvm.Messaging;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Structural.Hosts.Viewport;

public sealed class PhysicalViewport : FrameworkElement
{
    private readonly IMessenger messenger;
    private readonly List<(ObjectId Id, Geometry Shape)> hits = [];
    private Point start;
    private Point last;
    public PhysicalModel Model { get; set; }
    public ViewportViewModel Camera { get; } = new();
    public ObjectId? Selected { get; private set; }
    public bool Dark { get; }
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
        ClipToBounds = true;
        Focusable = true;
        bus.Register<PhysicalViewport, SelectionChanged>(this, static (view, message) =>
        {
            view.Selected = message.Id;
            view.InvalidateVisual();
        });
        MouseWheel += (_, e) =>
        {
            Camera.Wheel(e.Delta);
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
            if ((p - start).Length >= 4)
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
            if ((p - start).Length < 4)
            {
                Pick(p);
            }
        };
    }

    public void Pick(Point point)
    {
        foreach (var hit in hits.AsEnumerable().Reverse())
        {
            if (hit.Shape.FillContains(point) || hit.Shape.StrokeContains(new Pen(Brushes.Black, 10), point))
            {
                if (PickCorner != null)
                {
                    if (hit.Shape is EllipseGeometry)
                    {
                        PickCorner(hit.Id);
                    }
                    return;
                }
                messenger.Send(new SelectionChanged(hit.Id));
                return;
            }
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        hits.Clear();
        Brush Resource(string key) => (Brush)FindResource(key);
        var foreground = Resource(Dark ? "EditorLight" : "EditorInk");
        var accent = Resource(Dark ? "EditorHighlight" : "Accent");
        var pen = new Pen(Resource("Member"), 3);
        var selected = new Pen(accent, 6);
        var surface = Resource(Dark ? "Night" : "Paper");
        dc.DrawRectangle(surface, null, new Rect(RenderSize));
        var points = Camera.Project(Model, RenderSize);
        void Label(string text, Point point, Brush ink, double size = 12)
        {
            var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI Semibold"), size, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(formatted, point);
        }
        foreach (var area in Model.Areas)
        {
            var shape = new StreamGeometry();
            using (var geometry = shape.Open())
            {
                geometry.BeginFigure(points[area.Corners.First()], true, true);
                geometry.PolyLineTo(area.Corners.Skip(1).Select(id => points[id]).ToArray(), true, true);
            }
            shape.Freeze();
            var fill = (Selected == area.Id ? accent : Resource("Support")).Clone();
            fill.Opacity = Selected == area.Id ? 0.44 : 0.2;
            dc.DrawGeometry(fill, Selected == area.Id ? selected : new Pen(Resource("Support"), 1.5), shape);
            hits.Add((area.Id, shape));
        }
        foreach (var frame in Model.Frames)
        {
            var line = new LineGeometry(points[frame.I], points[frame.J]);
            dc.DrawGeometry(null, frame.Id == Selected ? selected : pen, line);
            hits.Add((frame.Id, line));
        }
        var guide = new Pen(accent, 2) { DashStyle = DashStyles.Dash };
        for (int i = 1; i < Draft.Count; i++)
        {
            dc.DrawLine(guide, points[Draft[i - 1]], points[Draft[i]]);
        }
        foreach (var point in Model.Points)
        {
            var center = points[point.Id];
            int corner = Draft.IndexOf(point.Id);
            bool active = corner >= 0 || point.Id == Selected;
            if (corner >= 0)
            {
                Label((corner + 1).ToString(CultureInfo.CurrentCulture), center + new Vector(-20, -20), accent, 15);
            }
            var joint = new EllipseGeometry(center, active ? 7 : 4, active ? 7 : 4);
            dc.DrawGeometry(active ? accent : foreground, new Pen(surface, 1), joint);
            hits.Add((point.Id, joint));
            if (point.Restraints != Restraint.Free)
            {
                dc.DrawLine(new Pen(Resource("Support"), 3), center + new Vector(-8, 8), center + new Vector(8, 8));
            }
            if (active || Model.Points.Length <= 24)
            {
                Label(point.Label, center + new Vector(9, -17), active ? accent : foreground);
            }
        }
        Label(Camera.Plan ? "XY   /   PLAN" : "XYZ   /   ORTHOGRAPHIC", new(18, 15), foreground);
        if (points.Count == 0)
        {
            Label("Add a point to start the model", new(24, 72), foreground, 16);
        }
    }
}
