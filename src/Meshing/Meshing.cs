using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Core.Units;
using System.Collections.Immutable;

namespace Structural.Analysis.Meshing;

public static class Meshing
{
    public static Building Build(PhysicalModel model, CancellationToken token = default)
    {
        model.Validate(token).ThrowIfInvalid();
        AnalysisSupport.Check(model).ThrowIfInvalid();
        var imported = model.Imported;
        if (imported != null && imported.Binding != SnapshotEncoding.Binding(model))
        {
            throw new InvalidDataException("MS1204 Imported topology or its source changed. Regenerate the preparation.");
        }
        var definitions = model.Definitions;
        var materials = definitions.Materials.ToDictionary(m => m.Id);
        var frameSections = definitions.FrameSections.ToDictionary(s => s.Id);
        var shells = definitions.ShellSections.ToDictionary(s => s.Id);
        var gravity = definitions.LoadPatterns.Single(p => p.Id == model.GravityPattern).SelfWeightMultiplier;
        var points = model.Points.ToDictionary(p => p.Id);
        var plan = FloorRules.Validate(model, points, token);
        var indices = model.Points.Select((point, index) => (point.Id, index)).ToDictionary(p => p.Id, p => p.index);
        var nodes = model.Points.Select(p => new FloorNode(p.Label, p.Story.Value, p.Position, (int)p.Assignments.Restraints)).ToImmutableArray();
        var frames = ImmutableArray.CreateBuilder<Frame>();
        var panels = ImmutableArray.CreateBuilder<WallTriangle>();
        var links = ImmutableArray.CreateBuilder<PhysicalObject>();
        var mass = new double[nodes.Length];
        var loads = new double[nodes.Length];
        var owners = new Dictionary<ObjectId, List<int>>();
        bool factored = model.Frames.Any(f => (f.MassModifier ?? 1) != 1 || (f.WeightModifier ?? 1) != 1) ||
            model.Areas.Any(a => a.Modifiers.Mass != 1 || a.Modifiers.Weight != 1) ||
            definitions.FrameSections.Any(s => s.Modifiers is { } m && (m.Mass != 1 || m.Weight != 1)) ||
            definitions.ShellSections.Any(s => s.Modifiers is { } m && (m.Mass != 1 || m.Weight != 1));
        bool resolve = factored || plan.Transferred.Count > 0 || gravity != 1 || materials.Values.Any(m => m.MassDensity != m.WeightDensity / SiUnits.StandardGravity);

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

        void Segment(FrameObject owner, string label, ObjectId start, ObjectId end, FrameFactors? factors)
        {
            token.ThrowIfCancellationRequested();
            int i = Node(start);
            int j = Node(end);
            var section = frameSections[owner.Section];
            var material = materials[section.Material];
            var elastic = new Elastic(material.E, material.Nu, material.WeightDensity);
            var rectangle = Equivalent(section, factors);
            Link(owner.Id, frames.Count);
            frames.Add(new Frame(label, i, j, elastic, rectangle.Width, rectangle.Depth, rectangle.Factors, section.Id.Value)
            {
                UsesGeneralSection = section is GeneralSection,
                FloorLoadNPerM = plan.LineLoads.GetValueOrDefault(owner.Id),
                Assignments = owner.Assignments
            });
            if (plan.LineLoads.TryGetValue(owner.Id, out double lineLoad))
            {
                double endLoad = lineLoad * (nodes[j].Position - nodes[i].Position).Length() / 2;
                loads[i] -= endLoad;
                loads[j] -= endLoad;
            }
            material = Scale(material, (owner.MassModifier ?? 1) * (section.Modifiers?.Mass ?? 1),
                (owner.WeightModifier ?? 1) * (section.Modifiers?.Weight ?? 1));
            Lump(material, rectangle.Width * rectangle.Depth * (nodes[j].Position - nodes[i].Position).Length(), i, j);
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
            if (plan.Transferred.Contains(owner.Id))
            {
                material = material with { WeightDensity = 0 };
            }
            Lump(material, normal.Length() * 0.5 * section.Thickness, i, j, k);
        }

        if (imported != null)
        {
            var lines = model.Frames.ToDictionary(f => f.Id);
            var areas = model.Areas.ToDictionary(a => a.Id);
            foreach (var segment in imported.Segments)
            {
                Segment(lines[segment.Owner], segment.Label, segment.I, segment.J, segment.Factors);
            }
            foreach (var triangle in imported.Triangles)
            {
                Triangle(areas[triangle.Owner], triangle.Label, triangle.I, triangle.J, triangle.K);
            }
        }
        foreach (var frame in model.Frames)
        {
            token.ThrowIfCancellationRequested();
            if (imported == null)
            {
                Segment(frame, $"{frame.Label}@{frame.Story.Value}", frame.I, frame.J, frame.Factors);
            }
            var type = frame.Role(points).ToString().ToUpperInvariant();
            links.Add(new PhysicalObject(frame.Label, frame.Story.Value, type, frame.Section.Value,
                [Node(frame.I), Node(frame.J)], [.. owners[frame.Id]], frame.SourceLine)
            {
                RoleOverride = frame.RoleOverride
            });
        }
        foreach (var area in model.Areas)
        {
            token.ThrowIfCancellationRequested();
            if (imported == null)
            {
                var corners = area.Corners;
                for (int offset = 1; offset < corners.Length - 1; offset++)
                {
                    Triangle(area, $"{area.Label}@{area.Story.Value}/{offset}", corners[0], corners[offset], corners[offset + 1]);
                }
            }
            links.Add(new(area.Label, area.Story.Value, area.IsWall ? "WALL" : "FLOOR", area.Section.Value,
                [.. area.Corners.Select(Node)], [.. owners[area.Id]], area.SourceLine));
        }
        var input = imported?.Input;
        if (resolve && input == null)
        {
            const int dofs = 6;
            int next = 0;
            var equations = ImmutableArray.CreateBuilder<int>();
            foreach (var node in nodes)
            {
                token.ThrowIfCancellationRequested();
                for (int component = 0; component < dofs; component++)
                {
                    equations.Add((node.Restraints & (1 << component)) == 0 ? next++ : -1);
                }
            }
            var stories = definitions.Stories.OrderBy(s => s.Elevation).Select(s => new Story(s.Id.Value, s.Elevation));
            input = new(string.Empty, [.. stories], [.. loads], [.. mass], equations.ToImmutable(), [], 0,
                "Native lateral element mass and nodal gravity", links.ToImmutable(), []);
        }
        var building = new Building(nodes, frames.ToImmutable(), panels.ToImmutable(), input,
            input == null ? links.ToImmutable() : default)
        {
            Diaphragms = [.. model.Points.Where(point => plan.Groups.ContainsKey(point.Id))
                .GroupBy(point => plan.Groups[point.Id])
                .Select(group => new RigidDiaphragm(group.Key, [.. group.Select(point => Node(point.Id))]))]
        };
        SnapshotValidation.Validate(building, token).ThrowIfInvalid();
        return building;
    }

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
