using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using System.Windows;

namespace Structural;

internal sealed record SelectionChanged(ObjectId Id);
internal sealed record ModelRow(StructuralObject Item, string Kind)
{
    public string Caption => $"{Item.Label}     {Kind}   ·   {Item.Story.Value}";
}

internal sealed class ModelExplorerViewModel(IMessenger messenger)
{
    public ModelRow[] Rows { get; private set; } = [];
    public void Select(ObjectId id) => messenger.Send(new SelectionChanged(id));

    public void Refresh(PhysicalModel model, CancellationToken token)
    {
        var points = model.Points.ToDictionary(p => p.Id);
        var rows = new List<ModelRow>();
        foreach (var frame in model.Frames)
        {
            token.ThrowIfCancellationRequested();
            rows.Add(new(frame, frame.Role(points).ToString()));
        }
        rows.AddRange(model.Areas.Select(a => new ModelRow(a, a is WallObject ? "Wall" : "Floor")));
        rows.AddRange(model.Points.Select(p => new ModelRow(p, "Point")));
        Rows = [.. rows];
    }

    public static IEnumerable<(string Title, IEnumerable<object> Items)> Branches(Structure model)
    {
        yield return ($"Joints   ({model.Joints.Length})", model.Joints.Cast<object>());
        yield return ($"Truss bars   ({model.Bars.Length})", model.Bars.Cast<object>());
    }
}

internal sealed partial class ResultsViewModel : ObservableObject
{
    public static string FormatTruss(Structure m, Result r)
    {
        return $"Free DOF residual   {r.MaxResidual:G3} N     |     Axial forces (N)    + tension\n" +
        string.Join("     ", m.Bars.Select((b, i) => $"B{b.Id}   {r.Axial[i]:G6}")) +
        "\nJoint       UX / UY / UZ (m)                         RX / RY / RZ reactions (N)\n" +
        string.Join("\n", m.Joints.Select((j, i) => $"{j.Id,-7} {string.Join("  ", r.Displacement.Skip(i * 3).Take(3).Select(x => x.ToString("G6"))),-42} {string.Join("  ", r.Reaction.Skip(i * 3).Take(3).Select(x => x.ToString("G6")))}"));
    }
    [ObservableProperty] private string summary = "No analysis for this revision";
    public void Refresh(VersionedStudy? output)
    {
        if (output == null)
        {
            Summary = "No analysis for this revision";
            return;
        }
        var result = output.Study.Result;
        const int vertical = 2;
        string period = result.Modes.Length == 0 ? "" : $"    ·    T1  {result.Modes.First().Period:F4} s";
        Summary = $"Base FZ  {result.Base[vertical] / 1000:N3} kN{period}    ·    Residual  {result.ResidualN:G3} N";
    }
}

internal sealed class ViewportViewModel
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
