using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Structural.Core.Diagnostics;

namespace Structural.Hosts.Viewport;

/// <summary>Latch the tool and modifiers on press so the preview matches the release.</summary>
internal sealed class ViewportDrag(Point origin, MouseButton button, ModifierKeys modifiers, bool selecting)
{
    private readonly Point start = origin;
    private Point last = origin;
    private readonly bool pan = modifiers.HasFlag(ModifierKeys.Shift);
    public MouseButton Button => button;
    public bool Extend => selecting && modifiers.HasFlag(ModifierKeys.Control);
    public bool IsWindow => selecting && button == MouseButton.Left && !pan && !modifiers.HasFlag(ModifierKeys.Alt);
    public bool Moved { get; private set; }
    public bool Crossing => last.X < start.X;
    public Rect Bounds => new(start, last);

    public void Move(Point point, ViewportViewModel camera)
    {
        if (!Moved && (point - start).Length < 4) return;
        Moved = true;
        if (!IsWindow) camera.Drag(point - last, pan);
        last = point;
    }

    public void Select(SelectionService selection, IEnumerable<(ObjectId Id, Geometry Shape)> hits)
    {
        var box = Bounds;
        var area = new RectangleGeometry(box);
        bool Inside(Geometry shape)
        {
            if (box.Contains(shape.Bounds)) return true;
            if (!Crossing || !box.IntersectsWith(shape.Bounds)) return false;
            // A frame has no fill. Intersect its centreline with the box edges.
            if (shape is LineGeometry line)
            {
                var a = line.StartPoint;
                var delta = line.EndPoint - a;
                double Side(Point p) => Vector.CrossProduct(delta, p - a);
                double min = Side(new(delta.Y > 0 ? box.Right : box.Left, delta.X > 0 ? box.Top : box.Bottom));
                double max = Side(new(delta.Y > 0 ? box.Left : box.Right, delta.X > 0 ? box.Bottom : box.Top));
                return min <= 0 && max >= 0;
            }
            return area.FillContainsWithDetail(shape) != IntersectionDetail.Empty;
        }
        var ids = hits.Where(hit => Inside(hit.Shape)).Select(hit => hit.Id);
        if (Extend) selection.Add(ids);
        else selection.Set(ids);
    }
}
