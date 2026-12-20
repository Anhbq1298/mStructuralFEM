using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Core.Units;
using System.Collections.Immutable;

namespace Structural.Analysis.Meshing;

public static class Meshing
{
    public static Building Build(PhysicalModel model, CancellationToken token = default) => Compile(model, token).Building;

    /// <summary>The analytical model, and a report when the automatic mesh made it.</summary>
    public static (Building Building, MeshReport? Report) Compile(PhysicalModel model, CancellationToken token = default)
    {
        model.Validate(token).ThrowIfInvalid();
        AnalysisSupport.Check(model.WithNames()).ThrowIfInvalid();
        var imported = model.Imported;
        if (imported != null && imported.Binding != SnapshotEncoding.Binding(model))
        {
            throw new InvalidDataException("MS1204 Imported topology or its source changed. Regenerate the preparation.");
        }
        model = model.WithNames();
        var definitions = model.Definitions;
        var materials = definitions.Materials.ToDictionary(m => m.Id);
        var frameSections = definitions.FrameSections.ToDictionary(s => s.Id);
        var shells = definitions.ShellSections.ToDictionary(s => s.Id);
        var gravity = definitions.LoadPatterns.Single(p => p.Id == model.GravityPattern).SelfWeightMultiplier;
        var points = model.Points.ToDictionary(p => p.Id);
        var groups = FloorRules.Validate(model, points, token);
        var mesh = definitions.Mesh is { } settings ? AutoMesh.Build(model, settings, token) : null;
        var indices = model.Points.Select((point, index) => (point.Id, index)).ToDictionary(p => p.Id, p => p.index);
        var nodes = model.Points.Select(p => new FloorNode(p.Label, p.Story.Value, p.Position, (int)p.Assignments.Restraints))
            .Concat((mesh?.Added ?? []).Select((p, i) => new FloorNode($"mesh~{i + 1}", p.Story, p.Position, (int)p.Restraints))).ToImmutableArray();
        var frames = ImmutableArray.CreateBuilder<Frame>();
        var panels = ImmutableArray.CreateBuilder<WallTriangle>();
        var quads = ImmutableArray.CreateBuilder<ShellQuad>();
        var links = ImmutableArray.CreateBuilder<PhysicalObject>();
        var own = ImmutableArray.CreateBuilder<FrameLoad>();
        var spans = ImmutableArray.CreateBuilder<FrameLoad>();
        ImmutableArray<JointSpring> springs = [.. model.Points.Select((p, i) => (p, i)).Where(x => x.p.Springs != null && x.p.Springs.Components().Any(k => k != 0))
            .Select(x => new JointSpring($"{x.p.Label}@{x.p.Story.Value}/spring", x.i, x.p.Springs!))];
        var mass = new double[nodes.Length];
        var loads = new double[nodes.Length];
        var passing = model.Areas.Where(a => a.Role == AreaRole.Floor && LoadCompiler.Transfers(model, a, shells[a.Section])).Select(a => a.Id).ToHashSet();
        var owners = new Dictionary<ObjectId, List<int>>();
        var diaphragms = model.Points.Where(point => groups.ContainsKey(point.Id)).GroupBy(point => groups[point.Id])
            .Select(group => (Name: group.Key, Nodes: group.Select(point => Node(point.Id)).ToList())).ToList();
        var relations = new CompiledMesh(model, nodes, frames, panels, quads, owners, mesh, [.. diaphragms.Select(d => d.Nodes)]);
        bool factored = model.Frames.Any(f => (f.MassModifier ?? 1) != 1 || (f.WeightModifier ?? 1) != 1) ||
            model.Areas.Any(a => a.Modifiers.Mass != 1 || a.Modifiers.Weight != 1) ||
            definitions.FrameSections.Any(s => s.Modifiers is { } m && (m.Mass != 1 || m.Weight != 1)) ||
            definitions.ShellSections.Any(s => s.Modifiers is { } m && (m.Mass != 1 || m.Weight != 1));
        bool trusses = model.Frames.Any(IsTruss);
        bool resolve = mesh != null || trusses || factored || passing.Count > 0 || definitions.MassSource is { Loads.IsDefaultOrEmpty: false } || gravity != 1 || materials.Values.Any(m => m.MassDensity != m.WeightDensity / SiUnits.StandardGravity);

        int Node(ObjectId id) => indices.TryGetValue(id, out int index) ? index :
            throw new InvalidDataException($"MS1202 Unknown mesh point {id}.");

        void Link(ObjectId owner, int index)
        {
            if (!owners.TryGetValue(owner, out var cells))
            {
                cells = [];
                owners.Add(owner, cells);
            }
            cells.Add(index);
        }

        static Material Scale(Material material, double mass, double weight) => mass == 1 && weight == 1 ? material :
            material with { MassDensity = material.MassDensity * mass, WeightDensity = material.WeightDensity * weight };

        void Lump(Material material, double volume, params ReadOnlySpan<int> corners)
        {
            foreach (int corner in corners)
            {
                mass[corner] += volume * material.MassDensity / corners.Length;
                loads[corner] -= volume * material.WeightDensity * gravity / corners.Length;
            }
        }

        bool IsTruss(FrameObject frame) => frameSections[frame.Section].Behavior == FrameBehavior.Truss;

        void Segment(FrameObject owner, string label, int i, int j, FrameFactors? factors, FrameAssignments? assignments)
        {
            token.ThrowIfCancellationRequested();
            var section = frameSections[owner.Section];
            var material = materials[section.Material];
            var elastic = new Elastic(material.E, material.Nu, material.WeightDensity);
            var rectangle = Equivalent(section, factors);
            Link(owner.Id, frames.Count);
            frames.Add(new Frame(label, i, j, elastic, rectangle.Width, rectangle.Depth, rectangle.Factors, section.Id.Value)
            {
                UsesGeneralSection = section is GeneralSection,
                Behavior = section.Behavior,
                Assignments = assignments
            });
            material = Scale(material, (owner.MassModifier ?? 1) * (section.Modifiers?.Mass ?? 1),
                (owner.WeightModifier ?? 1) * (section.Modifiers?.Weight ?? 1));
            double length = (nodes[j].Position - nodes[i].Position).Length(), area = rectangle.Width * rectangle.Depth;
            Lump(material, area * length, i, j);
            // The nodes hold the weight as a simple span. This entry adds the fixed ends. A bar has none.
            var line = new V3(0, 0, -area * material.WeightDensity * gravity);
            if (imported?.Input == null && section.Behavior != FrameBehavior.Truss && line.Z != 0) own.Add(new(frames.Count - 1, 0, length, line, line));
        }

        void Triangle(AreaObject owner, string label, ObjectId first, ObjectId second, ObjectId third)
        {
            token.ThrowIfCancellationRequested();
            int i = Node(first);
            int j = Node(second);
            int k = Node(third);
            var section = shells[owner.Section];
            var material = materials[section.Material];
            var elastic = new Elastic(material.E, material.Nu, material.WeightDensity);
            var modifiers = owner.Modifiers.Combine(section.Modifiers);
            double bending = section.Modeling is ShellModelingType.ShellThin or ShellModelingType.ShellThick ? modifiers.M11 : 0;
            Link(owner.Id, panels.Count);
            panels.Add(new(label, i, j, k, elastic, section.Thickness, modifiers.F11, bending, section.Id.Value)
            {
                Thick = section.Modeling == ShellModelingType.ShellThick
            });
            var normal = (nodes[j].Position - nodes[i].Position).Cross(nodes[k].Position - nodes[i].Position);
            material = Scale(material, modifiers.Mass, modifiers.Weight);
            if (passing.Contains(owner.Id))
            {
                material = material with { WeightDensity = 0 };
            }
            Lump(material, normal.Length() * 0.5 * section.Thickness, i, j, k);
        }

        void Quad(AreaObject owner, string label, int[] corners)
        {
            token.ThrowIfCancellationRequested();
            var section = shells[owner.Section];
            var material = materials[section.Material];
            var modifiers = owner.Modifiers.Combine(section.Modifiers);
            double bending = section.Modeling == ShellModelingType.Membrane ? 0 : modifiers.M11;
            Link(owner.Id, quads.Count);
            quads.Add(new(label, corners[0], corners[1], corners[2], corners[3], new(material.E, material.Nu, material.WeightDensity),
                section.Thickness, modifiers.F11, bending, section.Id.Value, bending > 0));
            material = Scale(material, modifiers.Mass, modifiers.Weight);
            var shares = relations.Quad(corners);
            for (int i = 0; i < 4; i++)
            {
                mass[corners[i]] += shares[i] * section.Thickness * material.MassDensity;
                loads[corners[i]] -= shares[i] * section.Thickness * material.WeightDensity * gravity;
            }
        }

        if (imported != null)
        {
            var lines = model.Frames.ToDictionary(f => f.Id);
            var areas = model.Areas.ToDictionary(a => a.Id);
            foreach (var segment in imported.Segments)
            {
                Segment(lines[segment.Owner], segment.Label, Node(segment.I), Node(segment.J), segment.Factors, lines[segment.Owner].Assignments);
            }
            foreach (var triangle in imported.Triangles)
            {
                Triangle(areas[triangle.Owner], triangle.Label, triangle.I, triangle.J, triangle.K);
            }
        }
        for (int n = 0; n < model.Frames.Length; n++)
        {
            var frame = model.Frames[n];
            token.ThrowIfCancellationRequested();
            if (mesh != null)
            {
                // A bar passes mesh nodes by. A joint in its length would make it a mechanism.
                int[] path = IsTruss(frame) ? [mesh.Frames[n][0], mesh.Frames[n][^1]] : [.. mesh.Frames[n]];
                for (int part = 1; part < path.Length; part++)
                {
                    bool first = part == 1;
                    bool last = part == path.Length - 1;
                    Segment(frame, $"{frame.Label}@{frame.Story.Value}{(path.Length == 2 ? "" : $"/{part}")}", path[part - 1], path[part],
                        first || frame.Factors == null ? frame.Factors : frame.Factors with { ReleaseI = false }, Part(frame.Assignments, first, last));
                }
            }
            else if (imported == null)
            {
                Segment(frame, $"{frame.Label}@{frame.Story.Value}", Node(frame.I), Node(frame.J), frame.Factors, frame.Assignments);
            }
            var type = frame.Role(points).ToString().ToUpperInvariant();
            links.Add(new PhysicalObject(frame.Label, frame.Story.Value, type, frame.Section.Value,
                [Node(frame.I), Node(frame.J)], [.. owners[frame.Id]], frame.SourceLine)
            {
                Id = frame.Id,
                RoleOverride = frame.RoleOverride
            });
        }
        for (int n = 0; n < model.Areas.Length; n++)
        {
            var area = model.Areas[n];
            token.ThrowIfCancellationRequested();
            if (mesh != null)
            {
                foreach (var corners in mesh.Areas[n]) Quad(area, $"{area.Label}@{area.Story.Value}/{owners.GetValueOrDefault(area.Id)?.Count + 1 ?? 1}", corners);
                // An opening has no elements. A membrane floor only passes its weight to beams, and its mass to its corners.
                if (mesh.Areas[n].Count == 0)
                {
                    if (area.Role != AreaRole.Opening) Membrane(area, mesh.Planes[n]!.Area);
                    continue;
                }
            }
            else if (imported == null)
            {
                var corners = area.Corners;
                for (int offset = 1; offset < corners.Length - 1; offset++)
                {
                    Triangle(area, $"{area.Label}@{area.Story.Value}/{offset}", corners[0], corners[offset], corners[offset + 1]);
                }
            }
            links.Add(new(area.Label, area.Story.Value, area.IsWall ? "WALL" : "FLOOR", area.Section.Value,
                [.. area.Corners.Select(Node)], [.. owners[area.Id]], area.SourceLine)
            {
                Id = area.Id,
                AxisDegrees = area.LocalAxisDegrees ?? 0
            });
        }
        void Membrane(AreaObject area, double size)
        {
            var section = shells[area.Section];
            var modifiers = area.Modifiers.Combine(section.Modifiers);
            var material = Scale(materials[section.Material], modifiers.Mass, modifiers.Weight);
            Lump(material with { WeightDensity = 0 }, size * section.Thickness, [.. area.Corners.Select(Node)]);
            if (passing.Contains(area.Id)) return;
            foreach (var (corner, share) in relations.Shares(area)) loads[corner] -= share * section.Thickness * material.WeightDensity * gravity;
        }
        if (mesh != null) Join();

        // Every mesh node on a floor moves with its diaphragm.
        void Join()
        {
            var taken = diaphragms.SelectMany(d => d.Nodes).ToHashSet();
            for (int n = 0; n < model.Areas.Length; n++)
            {
                var area = model.Areas[n];
                if (area.Role != AreaRole.Floor || !groups.TryGetValue(area.Corners[0], out var name) || area.Assignments.Diaphragm == null) continue;
                token.ThrowIfCancellationRequested();
                var plane = mesh!.Planes[n]!;
                var own = diaphragms.Single(d => d.Name == name).Nodes;
                foreach (int i in CompiledMesh.On(plane, nodes))
                {
                    if (!taken.Add(i)) continue;
                    if ((nodes[i].Restraints & 0b100011) != 0)
                    {
                        throw new InvalidDataException($"MS1601 Joint {nodes[i].Point} lies on a rigid floor and is supported in its plane.");
                    }
                    own.Add(i);
                }
            }
        }

        var compiler = new LoadCompiler(model, relations, token);
        foreach (var floor in model.Areas.Where(a => passing.Contains(a.Id)))
        {
            var section = shells[floor.Section];
            double pressure = materials[section.Material].WeightDensity * section.Thickness * gravity * floor.Modifiers.Combine(section.Modifiers).Weight;
            if (pressure != 0) spans.AddRange(compiler.Weight(floor, pressure, loads));
        }
        compiler.Objects();
        compiler.AddMass(mass, SiUnits.StandardGravity);
        compiler.Diaphragms(mass);
        var input = imported?.Input is { } prepared ? prepared with { Objects = Identify(model, prepared.Objects) } : null;
        if (resolve && input == null)
        {
            const int dofs = 6;
            int next = 0;
            var equations = ImmutableArray.CreateBuilder<int>();
            var turning = mesh == null && !trusses ? null : Turning();
            var tied = new bool[nodes.Length];
            foreach (int index in diaphragms.SelectMany(d => d.Nodes)) tied[index] = true;
            foreach (var node in nodes)
            {
                token.ThrowIfCancellationRequested();
                for (int component = 0; component < dofs; component++)
                {
                    int index = equations.Count / dofs;
                    bool free = (node.Restraints & (1 << component)) == 0 && (component < 3 || turning == null || turning[index] || component == 5 && tied[index]);
                    equations.Add(free ? next++ : -1);
                }
            }
            var stories = definitions.Stories.OrderBy(s => s.Elevation).Select(s => new Story(s.Id.Value, s.Elevation));
            input = new(string.Empty, [.. stories], [.. loads], [.. mass], equations.ToImmutable(), [], 0,
                "Native lateral element mass and nodal gravity", links.ToImmutable(), []);
        }
        // Nodes that meet only truss bars have no stiffness in rotation. Those that meet only membranes have none in rotation either, and none out of their plane.
        bool[] Turning()
        {
            var turning = new bool[nodes.Length];
            foreach (var f in frames.Where(f => f.Behavior != FrameBehavior.Truss)) turning[f.I] = turning[f.J] = true;
            foreach (var p in panels) turning[p.I] = turning[p.J] = turning[p.K] = true;
            foreach (var q in quads.Where(q => q.Bending > 0)) turning[q.I] = turning[q.J] = turning[q.K] = turning[q.L] = true;
            foreach (var s in springs.Where(s => s.Stiffness.Components().Skip(3).Any(k => k > 0))) turning[s.Node] = true;
            var normals = new Dictionary<int, V3>();
            var held = diaphragms.SelectMany(d => d.Nodes).Concat(Enumerable.Range(0, nodes.Length).Where(i => (nodes[i].Restraints & 3) == 3)).ToHashSet();
            var loose = new Dictionary<int, string>();
            foreach (var q in quads.Where(q => q.Bending == 0))
            {
                var normal = (nodes[q.K].Position - nodes[q.I].Position).Cross(nodes[q.L].Position - nodes[q.J].Position).Unit();
                foreach (int i in new[] { q.I, q.J, q.K, q.L })
                {
                    if (turning[i] || held.Contains(i)) continue;
                    if (normals.TryAdd(i, normal)) loose[i] = q.Id;
                    else if (normals[i].Cross(normal).Length() > 1e-6) loose.Remove(i);
                }
            }
            return loose.Count == 0 ? turning : throw new InvalidDataException(
                $"MS1205 Wall {loose.MinBy(x => x.Key).Value.Split('/')[0]} is a membrane without stiffness out of its plane at its mesh nodes. Use a shell section.");
        }

        var building = new Building(nodes, frames.ToImmutable(), panels.ToImmutable(), input,
            input == null ? links.ToImmutable() : default)
        {
            Diaphragms = [.. diaphragms.Select(d => new RigidDiaphragm(d.Name, [.. d.Nodes]))],
            Quads = quads.ToImmutable(),
            Patterns = compiler.Build(),
            WeightSpans = spans.ToImmutable(),
            OwnSpans = own.ToImmutable(),
            Others = [.. springs],
            JointMasses = [.. model.Points.Select((p, i) => (p, i)).Where(x => x.p.Mass != null).Select(x => new JointMass(x.i, x.p.Mass!))]
        };
        SnapshotValidation.Validate(building, token).ThrowIfInvalid();
        return (building, mesh == null ? null : mesh.Report with { Notes = [.. mesh.Report.Notes, .. compiler.Notes] });
    }

    // A prepared file names its objects by label and story only. This is the one place where names become identities.
    private static ImmutableArray<PhysicalObject> Identify(PhysicalModel model, ImmutableArray<PhysicalObject> objects)
    {
        var frames = model.Frames.ToDictionary(f => (f.Label, f.Story.Value), f => f.Id);
        var areas = model.Areas.ToDictionary(a => (a.Label, a.Story.Value), a => a.Id);
        return [.. objects.Select(o => o with { Id = (o.Joints.Length == 2 ? frames : areas).TryGetValue((o.Label, o.Story), out var id) ? id : null })];
    }

    // End settings stay with the end elements. The insertion point applies to all.
    private static FrameAssignments? Part(FrameAssignments? whole, bool first, bool last) => whole == null || first && last ? whole : new(
        new(first ? whole.Releases.I : default, last ? whole.Releases.J : default),
        new(first ? whole.Offsets.I : 0, last ? whole.Offsets.J : 0, whole.Offsets.RigidZoneFactor), whole.CardinalPoint);

    // Match area with a square reference. Scale each independent energy term to its supplied property.
    private static (double Width, double Depth, FrameFactors? Factors) Equivalent(FrameSection section, FrameFactors? factors)
    {
        if (section.Modifiers is { } m)
        {
            var assigned = factors ?? new FrameFactors();
            factors = assigned with
            {
                Axial = assigned.Axial * m.Area,
                ShearY = assigned.ShearY * m.As2,
                ShearZ = assigned.ShearZ * m.As3,
                Torsion = assigned.Torsion * m.J,
                Iy = assigned.Iy * m.I22,
                Iz = assigned.Iz * m.I33
            };
        }
        if (section is RectangleSection rectangle)
        {
            return (rectangle.Width, rectangle.Depth, factors);
        }
        var general = (GeneralSection)section;
        if (section.Behavior == FrameBehavior.Truss) return (Math.Sqrt(general.Area), Math.Sqrt(general.Area), factors);
        var initial = factors ?? new FrameFactors();
        double side = Math.Sqrt(general.Area);
        double inertia = general.Area * general.Area / 12;
        double torsion = general.Area * general.Area * (1d / 3 - 0.21 * (1 - 1d / 12));
        double shearArea = 5d / 6 * general.Area;
        return (side, side, initial with
        {
            Iy = initial.Iy * general.I22 / inertia,
            Iz = initial.Iz * general.I33 / inertia,
            Torsion = initial.Torsion * general.J / torsion,
            ShearY = initial.ShearY * general.As2 / shearArea,
            ShearZ = initial.ShearZ * general.As3 / shearArea
        });
    }
}
