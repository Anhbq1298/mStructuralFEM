using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Draws on grid intersections, segments or bays of one story. Existing objects stay and are not drawn over.
/// The optional region limits the drawing in grid coordinates.</summary>
public sealed record DrawOnGrid(string Grid, StoryId Story, GridDrawing Kind, string Section,
    (double MinX, double MinY, double MaxX, double MaxY)? Region = null) : GeometryCommand
{
    public override ObjectId Target => default;
    public override string Name => nameof(DrawOnGrid);

    private protected override void Edit(GeometryEdit edit)
    {
        var d = edit.Model.Definitions;
        var grid = (d.Grids.IsDefault ? [] : d.Grids).FirstOrDefault(g => g.Name == Grid) ?? throw new InvalidDataException("Unknown grid system.");
        var level = d.Stories.FirstOrDefault(s => s.Id == Story) ?? throw new InvalidDataException("Unknown story.");
        var below = d.Stories.Where(s => s.Elevation < level.Elevation).MaxBy(s => s.Elevation);
        if (Kind is GridDrawing.Columns or GridDrawing.Walls && below == null) throw new InvalidDataException("Choose a story above the base.");
        var r = Region ?? (double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity);
        double[] Lines(GridAxis axis, double min, double max) => [.. grid.Lines.Where(l => l.Axis == axis).Select(l => l.Ordinate)
            .Where(v => v >= min - GeometryEdit.Tolerance && v <= max + GeometryEdit.Tolerance).Distinct().Order()];
        var xs = Lines(GridAxis.X, r.MinX, r.MaxX);
        var ys = Lines(GridAxis.Y, r.MinY, r.MaxY);
        ObjectId At(double x, double y, double z) => edit.Joint(grid.ToGlobal(x, y, z));
        int before = edit.Model.Frames.Length + edit.Model.Areas.Length;
        void Frame(ObjectId i, ObjectId j, string prefix)
        {
            if (edit.Model.Frames.Any(f => f.I == i && f.J == j || f.I == j && f.J == i)) return;
            // The grid may turn a column section with it.
            double angle = prefix == "C" ? Math.IEEERemainder(grid.RotationDegrees * Math.PI / 180, 2 * Math.PI) : 0;
            edit.Model = edit.Model with
            {
                Frames = edit.Model.Frames.Add(new(edit.NextId(), edit.NextLabel(prefix, Story), Story, i, j, new(Section), null,
                    angle == 0 ? null : new(Angle: angle)))
            };
        }
        void Area(ImmutableArray<ObjectId> corners, AreaRole role)
        {
            if (edit.Model.Areas.Any(a => a.Corners.ToHashSet().SetEquals(corners))) return;
            edit.Model = edit.Model with
            {
                Areas = edit.Model.Areas.Add(new(edit.NextId(), edit.NextLabel(role == AreaRole.Wall ? "W" : "F", Story), Story, corners, new(Section), role))
            };
        }
        void Segment((double X, double Y) a, (double X, double Y) b)
        {
            double top = level.Elevation;
            if (Kind == GridDrawing.Beams) Frame(At(a.X, a.Y, top), At(b.X, b.Y, top), "B");
            else Area([At(a.X, a.Y, below!.Elevation), At(b.X, b.Y, below.Elevation), At(b.X, b.Y, top), At(a.X, a.Y, top)], AreaRole.Wall);
        }
        if (Kind == GridDrawing.Columns)
        {
            foreach (double y in ys)
            {
                foreach (double x in xs) Frame(At(x, y, below!.Elevation), At(x, y, level.Elevation), "C");
            }
        }
        else if (Kind == GridDrawing.Floors)
        {
            foreach (var (y0, y1) in ys.Zip(ys.Skip(1)))
            {
                foreach (var (x0, x1) in xs.Zip(xs.Skip(1)))
                {
                    double z = level.Elevation;
                    Area([At(x0, y0, z), At(x1, y0, z), At(x1, y1, z), At(x0, y1, z)], AreaRole.Floor);
                }
            }
        }
        else
        {
            foreach (double y in ys)
            {
                foreach (var (x0, x1) in xs.Zip(xs.Skip(1))) Segment((x0, y), (x1, y));
            }
            foreach (double x in xs)
            {
                foreach (var (y0, y1) in ys.Zip(ys.Skip(1))) Segment((x, y0), (x, y1));
            }
        }
        if (edit.Model.Frames.Length + edit.Model.Areas.Length == before) throw new InvalidDataException("Nothing new to draw on this grid.");
    }
}
