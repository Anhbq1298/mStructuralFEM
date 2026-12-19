using Structural.Core.Domain;

namespace Structural.Application.Queries;

/// <summary>Lists modelling problems that are valid data but usually mistakes. It changes nothing.</summary>
public static class GeometryCheck
{
    public static IReadOnlyList<GeometryIssue> Run(PhysicalModel model, double tolerance = 0.001, CancellationToken token = default)
    {
        if (!double.IsFinite(tolerance) || tolerance <= 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
        var issues = new List<GeometryIssue>();
        var points = model.Points.ToDictionary(p => p.Id);
        (long, long, long) Cell(V3 p) => ((long)Math.Floor(p.X / tolerance), (long)Math.Floor(p.Y / tolerance), (long)Math.Floor(p.Z / tolerance));
        var cells = new Dictionary<(long, long, long), List<PointObject>>();
        foreach (var p in model.Points)
        {
            token.ThrowIfCancellationRequested();
            var (x, y, z) = Cell(p.Position);
            for (int i = 0; i < 27; i++)
            {
                if (!cells.TryGetValue((x + i % 3 - 1, y + i / 3 % 3 - 1, z + i / 9 - 1), out var near)) continue;
                foreach (var q in near.Where(q => (q.Position - p.Position).Length() <= tolerance))
                {
                    issues.Add(new("Points closer than the tolerance", [q.Id, p.Id]));
                }
            }
            if (!cells.TryGetValue((x, y, z), out var own)) cells.Add((x, y, z), own = []);
            own.Add(p);
        }
        var used = model.Frames.SelectMany(f => new[] { f.I, f.J }).Concat(model.Areas.SelectMany(a => a.Corners)).ToHashSet();
        foreach (var p in model.Points.Where(p => !used.Contains(p.Id))) issues.Add(new("Unconnected point", [p.Id]));
        foreach (var f in model.Frames.Where(f => f.Length(points) <= tolerance)) issues.Add(new("Frame shorter than the tolerance", [f.Id]));
        foreach (var same in model.Frames.GroupBy(f => f.I.Value.CompareTo(f.J.Value) < 0 ? (f.I, f.J) : (f.J, f.I)).Where(g => g.Count() > 1))
        {
            issues.Add(new("Frames share both ends", [.. same.Select(f => f.Id)]));
        }
        foreach (var same in model.Areas.GroupBy(a => string.Join(' ', a.Corners.Select(c => c.Value).Order())).Where(g => g.Count() > 1))
        {
            issues.Add(new("Areas share all corners", [.. same.Select(a => a.Id)]));
        }
        foreach (var f in model.Frames)
        {
            token.ThrowIfCancellationRequested();
            var start = points[f.I].Position;
            var span = points[f.J].Position - start;
            double length = span.Length();
            if (length <= tolerance) continue;
            var axis = span.Unit();
            foreach (var p in model.Points.Where(p => p.Id != f.I && p.Id != f.J))
            {
                double s = (p.Position - start).Dot(axis);
                if (s > tolerance && s < length - tolerance && (p.Position - (start + axis * s)).Length() <= tolerance)
                {
                    issues.Add(new("Point on a frame that is not divided there", [f.Id, p.Id]));
                }
            }
        }
        return issues;
    }
}
