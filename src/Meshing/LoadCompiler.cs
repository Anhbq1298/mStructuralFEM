using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.Meshing;

/// <summary>Turns the assigned loads of the model into loads on its analytical nodes and frame elements. Force and moment stay the same.</summary>
internal sealed class LoadCompiler
{
    private const double Sliver = 0.02;
    private static readonly V3 Down = new(0, 0, -1);
    private readonly PhysicalModel model;
    private readonly CompiledMesh mesh;
    private readonly Dictionary<LoadPatternId, PatternBuilder> patterns;
    private readonly Dictionary<ObjectId, V3> points;
    private readonly Dictionary<ShellSectionId, ShellSection> shells;
    private readonly Lazy<LineSupports> supports;
    private readonly Dictionary<ObjectId, (FrameLoad[] Frames, JointLoad[] Joints)> transfers = [];
    private readonly Lazy<HashSet<(int, int)>> shared;
    private readonly HashSet<string> notes = [];
    private readonly CancellationToken token;

    public LoadCompiler(PhysicalModel model, CompiledMesh mesh, CancellationToken token)
    {
        this.model = model;
        this.mesh = mesh;
        this.token = token;
        patterns = model.Definitions.LoadPatterns.ToDictionary(p => p.Id, p => new PatternBuilder(p));
        points = model.Points.ToDictionary(p => p.Id, p => p.Position);
        shells = model.Definitions.ShellSections.ToDictionary(s => s.Id);
        shared = new(Shared);
        supports = new(() => new(mesh.Nodes, mesh.Frames, model.Areas.Where(a => a.IsWall).SelectMany(mesh.Cells)));
    }

    /// <summary>What the user should know about the way the loads went.</summary>
    public IReadOnlyCollection<string> Notes => notes;

    /// <summary>True for a floor without bending stiffness that hands its vertical load to beams and walls.</summary>
    public static bool Transfers(PhysicalModel model, AreaObject area, ShellSection section) => model.Imported?.Input == null &&
        area.Role == AreaRole.Floor && section.Modeling == ShellModelingType.Membrane && section.Distribution != GravityDistribution.Direct;

    /// <summary>Floor weight on the frames, with its static shares added to the nodal weights. Pressure is in N/m2, downward.</summary>
    public FrameLoad[] Weight(AreaObject floor, double pressure, double[] nodal)
    {
        var (frames, joints) = Transfer(floor);
        foreach (var load in joints) nodal[load.Node] += pressure * load.Fz;
        FrameLoad[] scaled = [.. frames.Select(l => l.Scale(pressure))];
        foreach (var load in scaled)
        {
            var (i, j, length) = mesh.Frame(load.Frame);
            var (first, second) = PatternBuilder.Ends(load, length);
            nodal[i] += first;
            nodal[j] += second;
        }
        return scaled;
    }

    /// <summary>Loads on joints, frames and areas. The mass needs them, and the diaphragm loads need the mass.</summary>
    public void Objects()
    {
        if (model.Loads is not { } loads) return;
        foreach (var load in loads.PointForces)
        {
            patterns[load.Pattern].Assign(new(mesh.Joint(load.Target), load.Force.X, load.Force.Y, load.Force.Z, load.Moment.X, load.Moment.Y, load.Moment.Z));
        }
        foreach (var load in loads.PointDisplacements) Move(load);
        var lines = model.Frames.ToDictionary(f => f.Id);
        foreach (var load in loads.FrameDistributed)
        {
            token.ThrowIfCancellationRequested();
            var direction = Direction(lines[load.Target], load.Direction);
            Line(lines[load.Target], load.From, load.To, direction * load.Start, direction * load.End, load.Moment, patterns[load.Pattern]);
        }
        foreach (var load in loads.FrameConcentrated)
        {
            Point(lines[load.Target], load.Position, Direction(lines[load.Target], load.Direction) * load.Value, load.Moment, patterns[load.Pattern]);
        }
        var areas = model.Areas.ToDictionary(a => a.Id);
        foreach (var load in loads.AreaUniform)
        {
            token.ThrowIfCancellationRequested();
            Area(areas[load.Target], Direction(areas[load.Target], load.Direction) * load.Value, patterns[load.Pattern]);
        }
        if (loads.AreaLoadSets.IsEmpty) return;
        var sets = model.Definitions.LoadSets.ToDictionary(s => s.Name, StringComparer.Ordinal);
        foreach (var load in loads.AreaLoadSets)
        {
            token.ThrowIfCancellationRequested();
            foreach (var row in sets[load.LoadSet].Rows) Area(areas[load.Target], Down * row.Value, patterns[row.Pattern]);
        }
    }

    /// <summary>Adds the mass in kg of the loads that the mass source names.</summary>
    public void AddMass(double[] mass, double gravity)
    {
        if (model.Definitions.MassSource is not { Loads.IsDefaultOrEmpty: false } source) return;
        foreach (var term in source.Loads) patterns[term.Pattern].AddDownward(mass, term.Factor / gravity, mesh.Frame);
        for (int i = 0; i < mass.Length; i++)
        {
            if (mass[i] < 0) throw new InvalidDataException($"MS1205 The loads of mass source {source.Name} point up at joint {mesh.Nodes[i].Point} and make its mass negative.");
        }
    }

    /// <summary>Global forces on diaphragms, shared by the mass of their joints.</summary>
    public void Diaphragms(double[] mass)
    {
        foreach (var load in model.Loads?.Diaphragm ?? [])
        {
            token.ThrowIfCancellationRequested();
            string name = $"{load.Diaphragm} at {load.Story.Value}";
            AreaObject[] floors = [.. model.Areas.Where(a => a.Diaphragm == load.Diaphragm && a.Story == load.Story && a.Role == AreaRole.Floor)];
            int[] joints = mesh.Diaphragm(load.Diaphragm, load.Story, floors);
            if (joints.Length == 0) throw Error(name, "has no joints.");
            V3 At(int node) => mesh.Nodes[node].Position;
            if (joints.Any(j => Math.Abs(At(j).Z - At(joints[0]).Z) > EdgeNet.Tolerance)) throw Error(name, "has joints on more than one level. Use one diaphragm name per level.");
            double total = joints.Sum(j => mass[j]);
            if (!(total > 0)) throw Error(name, "has no mass at its joints, so its load cannot be shared.");
            double x = joints.Sum(j => mass[j] * At(j).X) / total, y = joints.Sum(j => mass[j] * At(j).Y) / total;
            var (px, py) = load.Point switch
            {
                DiaphragmLoadPoint.CentreOfMass => (x, y),
                DiaphragmLoadPoint.User => (load.X, load.Y),
                _ => floors.Length > 0 ? mesh.Centre(floors) : throw Error(name, "has no floor, so it has no geometric centre. Use the centre of mass or a point.")
            };
            double moment = load.MZ + (px - x) * load.FY - (py - y) * load.FX;
            double polar = joints.Sum(j => mass[j] * ((At(j).X - x) * (At(j).X - x) + (At(j).Y - y) * (At(j).Y - y)));
            if (!(polar > 1e-12 * total))
            {
                // Rounding alone must not stop a load through the only point with mass.
                if (Math.Abs(moment) > 1e-9 * (Math.Abs(load.FX) + Math.Abs(load.FY))) throw Error(name, "has all its mass at one point, which cannot take a moment.");
                moment = 0;
                polar = 1;
            }
            foreach (int j in joints.Where(j => mass[j] != 0))
            {
                var force = new V3(mass[j] / total * load.FX - moment * mass[j] * (At(j).Y - y) / polar,
                    mass[j] / total * load.FY + moment * mass[j] * (At(j).X - x) / polar, 0);
                patterns[load.Pattern].Share(j, force);
                if (force.X != 0 && (mesh.Nodes[j].Restraints & 1) != 0 || force.Y != 0 && (mesh.Nodes[j].Restraints & 2) != 0)
                {
                    notes.Add($"A part of the load of pattern {load.Pattern.Value} on diaphragm {name} acts on the support {mesh.Nodes[j].Point} and goes straight to the ground.");
                }
            }
        }
    }

    public ImmutableArray<PatternLoads> Build() => [.. model.Definitions.LoadPatterns
        .OrderByDescending(p => p.Id == model.GravityPattern).Select(p => patterns[p.Id].Build())];

    private static InvalidDataException Error(string name, string problem) => new($"MS1601 Diaphragm {name} {problem}");

    private V3 Direction(FrameObject frame, LoadDirection direction)
    {
        if (Global(direction) is { } known) return known;
        var one = (points[frame.J] - points[frame.I]).Unit();
        var two = FrameAxes.Two(one, frame.Factors?.Angle ?? 0);
        return direction switch { LoadDirection.Local1 => one, LoadDirection.Local2 => two, _ => one.Cross(two) };
    }

    private V3 Direction(AreaObject area, LoadDirection direction) => Global(direction) ?? AreaAxes.Of([.. area.Corners.Select(c => points[c])],
        area.LocalAxisDegrees ?? 0)[direction - LoadDirection.Local1];

    private static V3? Global(LoadDirection direction) => direction switch
    {
        LoadDirection.GlobalX => new(1, 0, 0),
        LoadDirection.GlobalY => new(0, 1, 0),
        LoadDirection.GlobalZ => new(0, 0, 1),
        LoadDirection.Gravity => Down,
        _ => null
    };

    private void Move(PointDisplacement load)
    {
        var movements = patterns[load.Pattern].Movements;
        int joint = mesh.Joint(load.Target);
        movements.Add(new(joint, load.Translation, load.Rotation));
        // The mesh nodes of a supported edge follow a straight line between its joints.
        foreach (var held in mesh.Held(joint))
        {
            double Keep(double value, int component) => ((int)held.Restraints & (1 << component)) == 0 ? 0 : value * held.Share;
            V3 Part(V3 v, int first) => new(Keep(v.X, first), Keep(v.Y, first + 1), Keep(v.Z, first + 2));
            movements.Add(new(held.Node, Part(load.Translation, 0), Part(load.Rotation, 3)));
        }
    }

    /// <summary>The elements of a frame in order, with the fractions of its length at their nodes.</summary>
    private IEnumerable<(int Element, double I, double J, double Length)> Parts(FrameObject frame)
    {
        var origin = points[frame.I];
        var span = points[frame.J] - origin;
        double square = span.Dot(span);
        foreach (int element in mesh.Elements(frame))
        {
            var (i, j, length) = mesh.Frame(element);
            yield return (element, (mesh.Nodes[i].Position - origin).Dot(span) / square, (mesh.Nodes[j].Position - origin).Dot(span) / square, length);
        }
    }

    private void Line(FrameObject frame, double from, double to, V3 start, V3 end, bool moment, PatternBuilder pattern)
    {
        foreach (var (element, i, j, length) in Parts(frame))
        {
            double low = Math.Max(from, Math.Min(i, j)), high = Math.Min(to, Math.Max(i, j));
            if (high - low <= 1e-12) continue;
            V3 Value(double s) => start + (end - start) * ((s - from) / (to - from));
            double Place(double s) => Math.Clamp((s - i) / (j - i), 0, 1) * length;
            pattern.Frames.Add(i < j ? new(element, Place(low), Place(high), Value(low), Value(high), moment)
                : new(element, Place(high), Place(low), Value(high), Value(low), moment));
        }
    }

    private void Point(FrameObject frame, double position, V3 value, bool moment, PatternBuilder pattern)
    {
        foreach (var (element, i, j, length) in Parts(frame))
        {
            double at = (position - i) / (j - i) * length;
            if (at < -1e-9 || at > length + 1e-9) continue;
            var (first, second, _) = mesh.Frame(element);
            int node = at <= 1e-9 ? first : at >= length - 1e-9 ? second : -1;
            if (node < 0) pattern.Frames.Add(new(element, at, at, value, value, moment));
            else pattern.Assign(moment ? new(node, Mx: value.X, My: value.Y, Mz: value.Z) : new(node, value.X, value.Y, value.Z));
            return;
        }
        throw new InvalidDataException($"MS1205 A load on frame {frame.Label} at {frame.Story.Value} lies on none of its elements.");
    }

    private void Area(AreaObject area, V3 pressure, PatternBuilder pattern)
    {
        if (pressure.Z != 0 && Transfers(model, area, shells[area.Section]))
        {
            var (frames, joints) = Transfer(area);
            pattern.Frames.AddRange(frames.Select(l => l.Scale(-pressure.Z)));
            foreach (var load in joints) pattern.Share(load.Node, new(0, 0, -pressure.Z * load.Fz));
            pressure = pressure with { Z = 0 };
        }
        if (pressure == default) return;
        foreach (var (node, share) in mesh.Shares(area)) pattern.Share(node, pressure * share);
    }

    private static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);

    // Edges that two or more membrane floors have in common.
    private HashSet<(int, int)> Shared() => [.. model.Areas.Where(a => a.Role == AreaRole.Floor && Transfers(model, a, shells[a.Section]))
        .SelectMany(a => a.Corners.Select((c, i) => Key(mesh.Joint(c), mesh.Joint(a.Corners[(i + 1) % a.Corners.Length]))))
        .GroupBy(e => e).Where(g => g.Count() > 1).Select(g => g.Key)];

    // Loads of one unit of downward pressure.
    private (FrameLoad[] Frames, JointLoad[] Joints) Transfer(AreaObject floor)
    {
        if (transfers.TryGetValue(floor.Id, out var known)) return known;
        token.ThrowIfCancellationRequested();
        string name = $"{floor.Label} at {floor.Story.Value}";
        V3[] corners = [.. floor.Corners.Select(c => points[c])];
        var along = AreaAxes.Of(corners, floor.LocalAxisDegrees ?? 0)[0];
        var frames = new List<FrameLoad>();
        var joints = new List<JointLoad>();
        var edges = FloorTransfer.Split(corners, shells[floor.Section].Distribution, along, name, supports.Value.Holds);
        EdgeLoad[] loose = [.. edges.SelectMany(e => supports.Value.Put(e, Down, frames, joints)).Where(e => e.Area > 0)];
        // A sliver from an edge that is nearly parallel to the span goes to the joints at its ends, and so does the load of an edge
        // inside a deck. Any other edge needs a support.
        EdgeLoad[] inner = [.. loose.Where(e => shared.Value.Contains(Ends(e)))];
        if (loose.Except(inner).Sum(e => e.Area) > Sliver * edges.Sum(e => e.Area))
        {
            var edge = loose.Except(inner).MaxBy(e => e.Area);
            throw new InvalidDataException(FormattableString.Invariant(
                $"MS1205 Membrane floor {name} has no beam or wall for its load along the edge from ({edge.A.X:0.##}, {edge.A.Y:0.##}) to ({edge.B.X:0.##}, {edge.B.Y:0.##}) m. A truss member cannot carry it."));
        }
        if (inner.Sum(e => e.Area) > Sliver * edges.Sum(e => e.Area)) notes.Add($"Membrane floor {name} ends inside a deck without a beam. The load there goes to the joints at the ends of that edge.");
        foreach (var edge in loose)
        {
            double length = (edge.B - edge.A).Length();
            var (first, second) = PatternBuilder.Ends(new(0, edge.From, edge.To, Down * edge.Start, Down * edge.End), length);
            joints.Add(new(Corner(edge.A), Fz: first));
            joints.Add(new(Corner(edge.B), Fz: second));
        }
        (int, int) Ends(EdgeLoad edge) => Key(Corner(edge.A), Corner(edge.B));
        int Corner(V3 at) => mesh.Joint(floor.Corners.MinBy(c => (points[c] - at).Length()));
        return transfers[floor.Id] = ([.. frames], [.. joints]);
    }
}
