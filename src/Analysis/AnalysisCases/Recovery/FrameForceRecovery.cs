using Structural.Analysis.Elements;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;
using FrameElements = Structural.Analysis.Elements.Elements;

namespace Structural.Analysis.AnalysisCases;

internal static class FrameForceRecovery
{
    private const int LoadedStations = 9;
    private const double Near = 1e-9;

    public static ImmutableArray<FrameAction> EndForces(StructuralSystem system, double[] displacement, AppliedLoads loads, CancellationToken token)
    {
        var actions = new List<FrameAction>();
        for (int index = 0; index < system.Parts.Count; index++)
        {
            var part = system.Parts[index];
            if (part.Element is not IFrameResultElement frame) continue;
            token.ThrowIfCancellationRequested();
            actions.Add(new(part.Element.Id, [.. frame.EndForces(part.Stiffness, displacement, loads.On(index))]));
        }
        return [.. actions];
    }

    /// <summary>Internal forces along each physical frame, positive as a cut with its normal along local 1.</summary>
    public static ImmutableArray<FrameStation> Stations(StructuralSystem system, ImmutableArray<FrameAction> actions, AppliedLoads applied, double[] displacement, CancellationToken token)
    {
        var model = system.Building;
        var lines = ElementOwners.Of(model).Frames;
        ElementPart[] parts = [.. system.Parts.Where(p => p.Element is IFrameResultElement)];
        IFrameResultElement[] frames = [.. parts.Select(p => (IFrameResultElement)p.Element)];
        // Every case lists the same stations, so that combinations can add them row by row.
        var points = model.Patterns.SelectMany(p => p.Frames).Concat(model.OwnSpans).Concat(model.WeightSpans)
            .ToLookup(l => l.Frame, l => l.IsPoint ? l.From : (double?)null);
        V3 Pos(int index) => model.Nodes[index].Position;
        var stations = ImmutableArray.CreateBuilder<FrameStation>();
        for (int index = 0; index < frames.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var f = frames[index].Record;
            var line = index < lines.Length ? lines[index] : null;
            var owner = new MemberId(MemberFamily.Frame, line?.Label ?? f.Id, line?.Story ?? model.Nodes[f.J].Story);
            var span = Pos(f.J) - Pos(f.I);
            var origin = Pos(line?.Joints[0] ?? f.I);
            var direction = (Pos(line?.Joints[1] ?? f.J) - origin).Unit();
            double start = (Pos(f.I) - origin).Dot(direction);
            var settings = f.Assignments ?? new();
            int count = settings.Stations?.Count ?? (points.Contains(index) ? LoadedStations : 2);
            double clear = span.Length() - settings.Offsets.I - settings.Offsets.J;
            var local = actions[index].Local;
            var force = new V3(-local[0], -local[1], -local[2]);
            var moment = new V3(-local[3], -local[4], -local[5]);
            var arm = AssignedFrame.Arm(f, false);
            bool reversed = span.Dot(direction) < 0;
            var axes = FrameElements.Axes(span, f.Factors?.Angle ?? 0);
            var target = FrameElements.Axes(direction, f.Factors?.Angle ?? 0);
            V3 Orient(V3 value)
            {
                if (!reversed) return value;
                var global = axes[0] * -value.X - axes[1] * value.Y - axes[2] * value.Z;
                return new(target[0].Dot(global), target[1].Dot(global), target[2].Dot(global));
            }
            var loads = applied.On(index);
            var places = Enumerable.Range(0, count).Select(step => (Distance: arm.X + clear * step / (count - 1), After: false)).ToList();
            // A point load gets a station on each side of it.
            foreach (double at in points[index].OfType<double>().Distinct().Where(x => x > arm.X + Near && x < arm.X + clear - Near))
            {
                places.RemoveAll(p => Math.Abs(p.Distance - at) <= Near);
                places.AddRange([(at, false), (at, true)]);
            }
            foreach (var (distance, after) in reversed ? places.OrderDescending() : places.Order())
            {
                token.ThrowIfCancellationRequested();
                var (push, turn) = loads.Count == 0 ? default : ((IFrameLoadElement)frames[index]).Before(distance, after, loads);
                // The axial force of the preload acts off the axis where the frame has moved.
                var shifted = parts[index] is { Initial.F11: not 0 and var axial, Element: IBentFrame bent } ? bent.Offset(distance, displacement).Cross(new(axial, 0, 0)) : default;
                var cut = Orient(moment - (arm with { X = distance }).Cross(force) - turn - shifted);
                var result = Orient(force - push);
                stations.Add(new(owner, f.Id, start + (reversed ? -distance : distance),
                    result.X, result.Y, result.Z, cut.X, cut.Y, cut.Z)
                {
                    Object = line?.Id
                });
            }
        }
        return stations.ToImmutable();
    }
}
