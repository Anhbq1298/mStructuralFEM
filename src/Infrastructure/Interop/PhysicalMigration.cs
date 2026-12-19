using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Core.Units;
using System.Collections.Immutable;

namespace Structural.Application.Interop;

public static class PhysicalMigration
{
    public static PhysicalModel FromVersionOne(Building source, CancellationToken token = default)
    {
        NativeBuilding.Validate(source, token).ThrowIfInvalid();
        NativeBuilding.RequireVersionOneFrames(source);
        var stories = source.Input?.Stories ?? [.. source.Nodes.GroupBy(n => n.Story)
            .Select(group => new Story(group.Key, group.Min(n => n.Position.Z))).OrderBy(s => s.Elevation)];
        var levels = stories.Select((story, index) => new StoryDefinition(new(story.Name), story.Elevation,
            index == 0 ? 0 : story.Elevation - stories[index - 1].Elevation)).ToImmutableArray();
        var points = source.Nodes.Select(n => new PointObject(ObjectId.New(), n.Point, new(n.Story),
            n.Position, (Restraint)n.Restraints)).ToImmutableArray();
        ObjectId Point(int index) => points[index].Id;
        var materials = new Dictionary<Elastic, Material>();
        MaterialId MaterialFor(Elastic value)
        {
            if (!materials.TryGetValue(value, out var material))
            {
                material = new(new($"Material-{materials.Count + 1}"), MaterialKind.Other,
                    value.E, value.Nu, value.WeightDensity, value.WeightDensity / SiUnits.StandardGravity);
                materials.Add(value, material);
            }
            return material.Id;
        }
        var sections = new Dictionary<FrameSectionId, FrameSection>();
        var shells = new Dictionary<ShellSectionId, ShellSection>();
        var frames = ImmutableArray.CreateBuilder<FrameObject>();
        var areas = ImmutableArray.CreateBuilder<AreaObject>();
        var segments = new ImportedSegment[source.Frames.Length];
        var triangles = new ImportedTriangle[source.Panels.Length];
        var mapping = source.Input?.Objects ?? source.Members;
        bool frozen = source.Input != null;
        int lineIndex = 0;
        int triangleIndex = 0;
        foreach (var member in MemberCatalog.Classify(source, token))
        {
            token.ThrowIfCancellationRequested();
            var original = mapping.IsDefaultOrEmpty ? null : mapping[frames.Count + areas.Count];
            var id = ObjectId.New();
            var story = new StoryId(member.Story);
            int first = member.ElementIndices[0];
            if (member.Validation == "Section conflict")
            {
                throw new InvalidDataException($"MS1204 Conflicting section on {member.Label} at {member.Story}.");
            }
            if (member.Family == MemberFamily.Frame)
            {
                var frame = source.Frames[first];
                if (frame.UsesGeneralSection)
                {
                    throw new InvalidDataException("MS1204 Migrate the physical General definition, not an equivalent mesh.");
                }
                var key = new FrameSectionId(string.IsNullOrWhiteSpace(frame.Section) ? $"Rectangle-{first + 1}" : frame.Section);
                var section = new RectangleSection(key, MaterialFor(frame.Material), frame.Width, frame.Depth);
                if (!sections.TryAdd(key, section) && sections[key] != section)
                {
                    throw new InvalidDataException($"MS1204 Inconsistent section {key.Value}.");
                }
                var start = Point(original?.Joints.First() ?? frame.I);
                var end = Point(original?.Joints.Last() ?? frame.J);
                if (member.Role == MemberRole.Review)
                {
                    throw new InvalidDataException($"MS1204 Resolve conflicting frame geometry on {member.Label} at {member.Story}.");
                }
                frames.Add(new FrameObject(id, member.Label, story, start, end, key, original?.RoleOverride, frame.Factors)
                {
                    SourceLine = original?.SourceLine ?? 0
                });
                foreach (int index in member.ElementIndices)
                {
                    var cell = source.Frames[index];
                    if (cell.Width != frame.Width || cell.Depth != frame.Depth || cell.Material != frame.Material)
                    {
                        throw new InvalidDataException($"MS1204 Heterogeneous frame {member.Label}.");
                    }
                    frozen |= index != lineIndex || member.Elements != 1 || Point(cell.I) != start || Point(cell.J) != end;
                    segments[index] = new(cell.Id, id, Point(cell.I), Point(cell.J), cell.Factors);
                    lineIndex++;
                }
                continue;
            }
            var panel = source.Panels[first];
            if (member.Role is not (MemberRole.Floor or MemberRole.Wall))
            {
                throw new InvalidDataException($"MS1204 Resolve the area role of {member.Label} at {member.Story} before migration.");
            }
            var shellId = new ShellSectionId(string.IsNullOrWhiteSpace(panel.Section) ? $"Shell-{first + 1}" : panel.Section);
            var kind = panel.Bending == 0 ? ShellModelingType.Membrane : ShellModelingType.ShellThin;
            var material = MaterialFor(panel.Material);
            ShellSection shell = member.Role == MemberRole.Wall
                ? new WallSection(shellId, material, panel.Thickness, kind)
                : new SlabSection(shellId, material, panel.Thickness, kind);
            if (!shells.TryAdd(shellId, shell) && shells[shellId] != shell)
            {
                throw new InvalidDataException($"MS1204 Inconsistent section {shellId.Value}.");
            }
            ImmutableArray<ObjectId> corners = original == null
                ? [Point(panel.I), Point(panel.J), Point(panel.K)] : [.. original.Joints.Select(Point)];
            AreaObject area = member.Role == MemberRole.Wall
                ? AreaObject.Wall(id, member.Label, story, corners, shellId)
                : AreaObject.Floor(id, member.Label, story, corners, shellId);
            areas.Add(area with
            {
                SourceLine = original?.SourceLine ?? 0,
                MembraneScale = panel.MembraneScale,
                BendingScale = panel.Bending == 0 ? 1 : panel.Bending
            });
            int offset = 1;
            foreach (int index in member.ElementIndices)
            {
                var cell = source.Panels[index];
                if (cell.Material != panel.Material || cell.Thickness != panel.Thickness ||
                    cell.MembraneScale != panel.MembraneScale || cell.Bending != panel.Bending)
                {
                    throw new InvalidDataException($"MS1204 Heterogeneous shell {member.Label}.");
                }
                frozen |= index != triangleIndex || corners.Length > 4 || member.Elements != corners.Length - 2 ||
                    Point(cell.I) != corners[0] || Point(cell.J) != corners[offset] || Point(cell.K) != corners[offset + 1];
                triangles[index] = new(cell.Id, id, Point(cell.I), Point(cell.J), Point(cell.K));
                offset++;
                triangleIndex++;
            }
        }
        var pattern = new LoadPattern(new("SW"), LoadPatternType.Dead, 1);
        var definitions = new Definitions([.. materials.Values], [.. sections.Values], [.. shells.Values],
            levels, [pattern], new("Element mass"));
        var model = new PhysicalModel(DocVersion.New(), definitions, pattern.Id, points, frames.ToImmutable(), areas.ToImmutable());
        if (frozen)
        {
            var topology = new ImportedTopology([.. segments], [.. triangles], source.Input, "");
            model = model with { Imported = topology };
            model = model with { Imported = topology with { Binding = SnapshotEncoding.Binding(model) } };
        }
        model.Validate(token).ThrowIfInvalid();
        return model;
    }
}
