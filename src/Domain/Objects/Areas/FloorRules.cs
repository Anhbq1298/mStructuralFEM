using System.Collections.Immutable;
using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

public static class FloorRules
{
    public static FloorPlan Validate(PhysicalModel model, IReadOnlyDictionary<ObjectId, PointObject> points,
        CancellationToken token)
    {
        var groups = new Dictionary<ObjectId, string>();
        var loads = new Dictionary<ObjectId, double>();
        var transferred = new HashSet<ObjectId>();
        // Semi-rigid floors move by their own stiffness and need no constraint.
        var flexible = model.Definitions.Diaphragms.IsDefault ? [] :
            model.Definitions.Diaphragms.Where(d => d.Rigidity == DiaphragmRigidity.SemiRigid).Select(d => d.Name).ToHashSet();
        void Assign(ObjectId id, string? name)
        {
            if (name == null || flexible.Contains(name)) return;
            if (model.Imported != null || string.IsNullOrWhiteSpace(name) || !points.TryGetValue(id, out var point) ||
                (point.Restraints & (Restraint.U1 | Restraint.U2 | Restraint.R3)) != 0 ||
                groups.TryGetValue(id, out string? previous) && previous != name)
            {
                throw new InvalidDataException($"Invalid or conflicting diaphragm {name}. Require free UX, UY and RZ.");
            }
            groups[id] = name;
        }
        foreach (var point in points.Values)
        {
            token.ThrowIfCancellationRequested();
            Assign(point.Id, point.Assignments.Diaphragm);
        }
        var floors = model.Areas.Where(a => a is { Role: AreaRole.Floor }).ToArray();
        var gravity = model.Definitions.LoadPatterns.FirstOrDefault(p => p?.Id == model.GravityPattern)?.SelfWeightMultiplier ?? 0;
        var edges = new Lazy<ILookup<(ObjectId, ObjectId), FrameObject>>(() => model.Frames.ToLookup(f => (f.I, f.J)));
        foreach (var floor in floors)
        {
            token.ThrowIfCancellationRequested();
            if (floor.Corners.IsDefaultOrEmpty || floor.Corners.Any(id => !points.ContainsKey(id))) continue;
            foreach (var corner in floor.Corners) Assign(corner, floor.Assignments.Diaphragm);
            var section = model.Definitions.ShellSections.FirstOrDefault(s => s?.Id == floor.Section);
            if (section?.Modeling != ShellModelingType.Membrane || model.Imported?.Input != null) continue;
            // AnalysisSupport rejects a chosen distribution before a solve, so it only has to be storable here.
            if (section.Distribution != null) continue;
            double pressure = (model.Definitions.Materials.FirstOrDefault(m => m?.Id == section.Material)?.WeightDensity ?? 0)
                * section.Thickness * gravity * floor.Modifiers.Weight * (section.Modifiers?.Weight ?? 1);
            if (pressure == 0) continue;
            var ids = floor.Corners;
            var spans = ids.Select((id, i) => points[ids[(i + 1) % ids.Length]].Position - points[id].Position).ToArray();
            if (ids.Length != 4 || spans.Any(d => d.Length() <= 1e-10 || Math.Abs(d.Z) > 1e-9) ||
                spans.Where((d, i) => Math.Abs(d.Unit().Dot(spans[(i + 1) % 4].Unit())) > 1e-9).Any())
            {
                throw new InvalidDataException($"Floor {floor.Label} needs rectangular membrane supports.");
            }
            var supports = new FrameObject?[4];
            for (int i = 0; i < 4; i++)
            {
                var a = ids[i];
                var b = ids[(i + 1) % 4];
                var matches = edges.Value[(a, b)].Concat(edges.Value[(b, a)]).ToArray();
                if (matches.Length > 1) throw new InvalidDataException($"Ambiguous edge on {floor.Label}.");
                supports[i] = matches.FirstOrDefault();
            }
            var pairs = Enumerable.Range(0, 2).Where(i => supports[i] != null && supports[i + 2] != null).ToArray();
            if (supports.Count(s => s != null) == 3)
            {
                throw new InvalidDataException($"Three-edge support is unsupported on {floor.Label}.");
            }
            if (pairs.Length == 0) throw new InvalidDataException($"Floor {floor.Label} needs opposing supporting beams.");
            foreach (int pair in pairs)
            foreach (int index in new[] { pair, pair + 2 })
            {
                var beam = supports[index]!;
                if (beam.Factors is { ReleaseI: true } or { Angle: not 0 } ||
                    beam.Assignments is { } settings && (settings.Offsets != default || settings.Releases != default ||
                    settings.CardinalPoint is not (5 or 10 or 11)))
                {
                    throw new InvalidDataException($"Floor support {beam.Label} requires centered, unreleased, unrotated ends without offsets.");
                }
                loads[beam.Id] = loads.GetValueOrDefault(beam.Id) + pressure * spans[1 - pair].Length() / (2 * pairs.Length);
            }
            transferred.Add(floor.Id);
        }
        // One name can cover several floors. Each level is then its own rigid body.
        foreach (var name in groups.GroupBy(item => item.Value).ToArray())
        {
            var levels = name.GroupBy(item => Math.Round(points[item.Key].Position.Z / 1e-6)).ToArray();
            if (levels.Length == 1) continue;
            foreach (var level in levels)
            {
                foreach (var item in level) groups[item.Key] = $"{name.Key} @ {points[level.First().Key].Story.Value}";
            }
        }
        foreach (var group in groups.GroupBy(item => item.Value))
        {
            var first = points[group.First().Key];
            if (group.Count() < 2 || group.Any(p => Math.Abs(points[p.Key].Position.Z - first.Position.Z) > 1e-9) ||
                group.All(p => (points[p.Key].Position - first.Position).Length() <= 1e-10))
            {
                throw new InvalidDataException($"Diaphragm {group.Key} needs distinct nodes on one level.");
            }
        }
        return new(groups.ToImmutableDictionary(), loads.ToImmutableDictionary(), transferred.ToImmutableHashSet());
    }
}
