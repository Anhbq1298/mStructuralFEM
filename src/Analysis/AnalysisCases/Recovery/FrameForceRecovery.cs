using Structural.Analysis.Elements;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;
using FrameElements = Structural.Analysis.Elements.Elements;

namespace Structural.Analysis.AnalysisCases;

internal static class FrameForceRecovery
{
    public static ImmutableArray<FrameAction> EndForces(StructuralSystem system, double[] displacement, double gravity, CancellationToken token)
    {
        var actions = new List<FrameAction>();
        foreach (var part in system.Parts)
        {
            if (part.Element is not IFrameResultElement frame) continue;
            token.ThrowIfCancellationRequested();
            actions.Add(new(part.Element.Id, [.. frame.EndForces(part.Stiffness, displacement, gravity)]));
        }
        return [.. actions];
    }

    /// <summary>Internal forces along each physical frame, positive as a cut with its normal along local 1.</summary>
    public static ImmutableArray<FrameStation> Stations(StructuralSystem system, ImmutableArray<FrameAction> actions, double gravity, CancellationToken token)
    {
        var model = system.Building;
        var lines = ElementOwners.Of(model).Frames;
        IFrameResultElement[] frames = [.. system.Parts.Select(p => p.Element).OfType<IFrameResultElement>()];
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
            int count = settings.Stations?.Count ?? 2;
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
            double distributed = f.FloorLoadNPerM * gravity;
            for (int j = 0; j < count; j++)
            {
                token.ThrowIfCancellationRequested();
                int step = reversed ? count - 1 - j : j;
                double distance = arm.X + clear * step / (count - 1);
                var cut = Orient(moment - (arm with { X = distance }).Cross(force));
                var result = Orient(force with { Y = force.Y + distributed * distance });
                if (distributed != 0)
                {
                    cut = cut with { Z = cut.Z - distributed * distance * distance / 2 };
                }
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
