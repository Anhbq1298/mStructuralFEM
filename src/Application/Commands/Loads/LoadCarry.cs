using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Keeps every load in place when its object is divided, joined, turned or copied.</summary>
internal static class LoadCarry
{
    private const double Tolerance = 1e-12;

    public static PhysicalModel Drop(PhysicalModel model, ObjectId target)
    {
        if (model.Loads is not { } loads) return model;
        var left = loads.Rewrite(l => l.Target == target ? [] : [l]);
        return model with { Loads = left.IsEmpty ? null : left };
    }

    public static void Split(GeometryEdit edit, ObjectId frame, (ObjectId Id, double From, double To)[] parts)
    {
        edit.Loads = edit.Loads.Rewrite(load =>
        {
            if (load.Target != frame) return [load];
            var pieces = new List<IObjectLoad>();
            foreach (var (id, a, b) in parts)
            {
                double size = b - a;
                if (load is FrameConcentratedLoad p)
                {
                    if (p.Position >= a && (p.Position < b || b == 1)) pieces.Add(p with { Target = id, Position = Math.Clamp((p.Position - a) / size, 0, 1) });
                }
                else if (load is FrameDistributedLoad d)
                {
                    double lo = Math.Max(a, d.From);
                    double hi = Math.Min(b, d.To);
                    if (hi - lo <= Tolerance) continue;
                    double At(double s) => d.Start + (d.End - d.Start) * (s - d.From) / (d.To - d.From);
                    pieces.Add(d with
                    {
                        Target = id, Start = At(lo), End = At(hi),
                        From = Math.Clamp((lo - a) / size, 0, 1), To = Math.Clamp((hi - a) / size, 0, 1)
                    });
                }
            }
            return pieces.Select((x, i) => i == 0 ? x : Renew(x, edit.NextId()));
        });
    }

    public static void Join(GeometryEdit edit, ObjectId joined, (ObjectId Id, double Length)[] chain)
    {
        double total = chain.Sum(c => c.Length);
        var place = new Dictionary<ObjectId, (double Start, double Size)>();
        double at = 0;
        foreach (var (id, length) in chain)
        {
            place.Add(id, (at / total, length / total));
            at += length;
        }
        double Map(ObjectId id, double s) => Math.Clamp(place[id].Start + place[id].Size * s, 0, 1);
        var moved = edit.Loads.Rewrite(load => !place.ContainsKey(load.Target) ? [load] : load switch
        {
            FrameConcentratedLoad p => [p with { Target = joined, Position = Map(p.Target, p.Position) }],
            FrameDistributedLoad d => [d with { Target = joined, From = Map(d.Target, d.From), To = Map(d.Target, d.To) }],
            _ => [load]
        });
        // Pieces of one straight line of load become one again.
        var merged = new List<FrameDistributedLoad>();
        foreach (var d in moved.FrameDistributed.Where(d => d.Target == joined).OrderBy(d => d.From))
        {
            int i = merged.FindIndex(m => m.Pattern == d.Pattern && m.Direction == d.Direction && m.Moment == d.Moment &&
                Math.Abs(m.To - d.From) <= Tolerance && Math.Abs(m.End - d.Start) <= 1e-9 * Math.Max(1, Math.Abs(d.Start)) &&
                Math.Abs((m.End - m.Start) / (m.To - m.From) - (d.End - d.Start) / (d.To - d.From)) <= 1e-9 * Math.Max(1, Math.Abs(m.End) + Math.Abs(m.Start)));
            if (i < 0) merged.Add(d);
            else merged[i] = merged[i] with { To = d.To, End = d.End };
        }
        edit.Loads = moved with { FrameDistributed = [.. moved.FrameDistributed.Where(d => d.Target != joined), .. merged] };
    }

    // Local 1 and 3 flip, and distances run from the other end.
    public static void Reverse(GeometryEdit edit, ObjectId frame) => edit.Loads = edit.Loads.Rewrite(load =>
    {
        if (load.Target != frame) return [load];
        static double Sign(LoadDirection d) => d is LoadDirection.Local1 or LoadDirection.Local3 ? -1 : 1;
        return load switch
        {
            FrameConcentratedLoad p => [p with { Position = 1 - p.Position, Value = p.Value * Sign(p.Direction) }],
            FrameDistributedLoad d => [d with { From = 1 - d.To, To = 1 - d.From, Start = d.End * Sign(d.Direction), End = d.Start * Sign(d.Direction) }],
            _ => [load]
        };
    });

    public static void Spread(GeometryEdit edit, ObjectId area, ObjectId[] parts) => edit.Loads = edit.Loads.Rewrite(load =>
        load.Target != area ? [load] : parts.Select((id, i) => i == 0 ? Place(load, id) : Renew(Place(load, id), edit.NextId())));

    public static void MergeEqual(GeometryEdit edit, ObjectId keep, ObjectId gone)
    {
        static string Text(IObjectLoad l) => Renew(Place(l, default), default).ToString()!;
        IEnumerable<string> On(ObjectId id) => edit.Loads.ObjectLoads().Where(l => l.Target == id).Select(Text).Order(StringComparer.Ordinal);
        if (!On(keep).SequenceEqual(On(gone))) throw new InvalidDataException("The areas have different loads.");
        edit.Model = Drop(edit.Model, gone);
    }

    public static void Retarget(GeometryEdit edit, HashSet<ObjectId> from, ObjectId to)
    {
        edit.Loads = edit.Loads.Rewrite(l => [from.Contains(l.Target) ? Place(l, to) : l]);
        if (edit.Loads.PointDisplacements.GroupBy(x => (x.Target, x.Pattern)).Any(g => g.Count() > 1))
        {
            throw new InvalidDataException("Two merged joints have prescribed movements in the same pattern. Delete one first.");
        }
    }

    public static void Copy(GeometryEdit edit, ObjectId from, ObjectId to, CopyTransform copy, bool floor)
    {
        // Copying a whole selection runs this per object, so read the source loads once each time.
        var made = edit.Loads.ObjectLoads().Where(l => l.Target == from).SelectMany(l => Turn(Place(l, to), copy, floor))
            .Select(l => Renew(l, edit.NextId())).ToArray();
        if (made.Length == 0) return;
        bool first = true;
        edit.Loads = edit.Loads.Rewrite(l =>
        {
            if (!first) return [l];
            first = false;
            return [l, .. made];
        });
    }

    private static IEnumerable<IObjectLoad> Turn(IObjectLoad load, CopyTransform copy, bool floor)
    {
        V3 Vector(V3 v) => copy.Vector(v);
        // A mirror turns moments the other way from forces.
        V3 Axial(V3 v) => copy.Mirror ? copy.Vector(v) * -1 : copy.Vector(v);
        if (load is PointForce f) return [f with { Force = Vector(f.Force), Moment = Axial(f.Moment) }];
        if (load is PointDisplacement u) return [u with { Translation = Vector(u.Translation), Rotation = Axial(u.Rotation) }];
        if (load is AreaLoadSet) return [load];
        var (direction, moment) = load switch
        {
            FrameConcentratedLoad p => (p.Direction, p.Moment),
            FrameDistributedLoad d => (d.Direction, d.Moment),
            AreaUniformLoad a => (a.Direction, false),
            _ => throw new InvalidDataException("Unknown load kind.")
        };
        if (floor && direction is LoadDirection.Local1 or LoadDirection.Local2 && (copy.Turn != 0 || copy.Mirror))
        {
            throw new InvalidDataException("A floor load along local 1 or 2 cannot be turned. Use a global direction.");
        }
        double flip = moment && copy.Mirror ? -1 : 1;
        bool area = load is AreaUniformLoad;
        // The mirrored frame keeps local 1 and 2, the mirrored wall keeps local 2 and 3.
        if (copy.Mirror && direction == (area ? LoadDirection.Local1 : LoadDirection.Local3)) flip = -flip;
        if (direction is not (LoadDirection.GlobalX or LoadDirection.GlobalY)) return [Scale(load, direction, flip)];
        var axis = Vector(direction == LoadDirection.GlobalX ? new(1, 0, 0) : new(0, 1, 0));
        var result = new List<IObjectLoad>();
        if (Math.Abs(axis.X) > Tolerance) result.Add(Scale(load, LoadDirection.GlobalX, flip * axis.X));
        if (Math.Abs(axis.Y) > Tolerance) result.Add(Scale(load, LoadDirection.GlobalY, flip * axis.Y));
        return result;
    }

    private static IObjectLoad Scale(IObjectLoad load, LoadDirection direction, double factor) => load switch
    {
        FrameConcentratedLoad p => p with { Direction = direction, Value = p.Value * factor },
        FrameDistributedLoad d => d with { Direction = direction, Start = d.Start * factor, End = d.End * factor },
        AreaUniformLoad a => a with { Direction = direction, Value = a.Value * factor },
        _ => load
    };

    private static IObjectLoad Place(IObjectLoad load, ObjectId target) => load switch
    {
        PointForce x => x with { Target = target },
        PointDisplacement x => x with { Target = target },
        FrameConcentratedLoad x => x with { Target = target },
        FrameDistributedLoad x => x with { Target = target },
        AreaUniformLoad x => x with { Target = target },
        AreaLoadSet x => x with { Target = target },
        _ => throw new InvalidDataException("Unknown load kind.")
    };

    private static IObjectLoad Renew(IObjectLoad load, ObjectId id) => load switch
    {
        PointForce x => x with { Id = id },
        PointDisplacement x => x with { Id = id },
        FrameConcentratedLoad x => x with { Id = id },
        FrameDistributedLoad x => x with { Id = id },
        AreaUniformLoad x => x with { Id = id },
        AreaLoadSet x => x with { Id = id },
        _ => throw new InvalidDataException("Unknown load kind.")
    };
}
