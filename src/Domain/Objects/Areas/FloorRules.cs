using System.Collections.Immutable;
using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Finds the rigid floor of each joint. A shared name makes one rigid body per level.</summary>
public static class FloorRules
{
    public static ImmutableDictionary<ObjectId, string> Validate(PhysicalModel model, IReadOnlyDictionary<ObjectId, PointObject> points,
        CancellationToken token)
    {
        var groups = new Dictionary<ObjectId, string>();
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
        foreach (var floor in model.Areas.Where(a => a is { Role: AreaRole.Floor }))
        {
            token.ThrowIfCancellationRequested();
            if (floor.Corners.IsDefaultOrEmpty || floor.Corners.Any(id => !points.ContainsKey(id))) continue;
            foreach (var corner in floor.Corners) Assign(corner, floor.Assignments.Diaphragm);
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
        return groups.ToImmutableDictionary();
    }
}
