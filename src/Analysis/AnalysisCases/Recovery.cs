using Structural.Analysis.Elements;
using FrameElements = Structural.Analysis.Elements.Elements;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

internal static class Recovery
{
    public static ResultStore Build(Building model, FrameAction[] actions, double[] displacement,
        ElementRegistry registry, double gravity, CancellationToken token)
    {
        var lines = new PhysicalObject?[model.Frames.Length];
        var surfaces = new PhysicalObject?[model.Panels.Length + model.Quads.Length];
        var members = model.Input?.Objects ?? model.Members;
        if (!members.IsDefault)
        {
            foreach (var member in members)
            {
                token.ThrowIfCancellationRequested();
                var owners = member.Joints.Length == 2 ? lines : surfaces;
                foreach (int index in member.ElementIndices)
                {
                    owners[index] = member;
                }
            }
        }
        V3 Pos(int index) => model.Nodes[index].Position;
        var stations = ImmutableArray.CreateBuilder<FrameStation>();
        for (int index = 0; index < lines.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var f = model.Frames[index];
            var line = lines[index];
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
                    result.X, result.Y, result.Z, cut.X, cut.Y, cut.Z));
            }
        }
        var shells = ImmutableArray.CreateBuilder<ShellResult>();
        for (int index = 0; index < model.Panels.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var panel = model.Panels[index];
            var surface = surfaces[index];
            var owner = new MemberId(MemberFamily.Shell, surface?.Label ?? panel.Id,
                surface?.Story ?? model.Nodes[panel.I].Story);
            int width = panel.Bending == 0 ? 3 : 6;
            var u = new double[3 * width];
            Array.Copy(displacement, 6 * panel.I, u, 0, width);
            Array.Copy(displacement, 6 * panel.J, u, width, width);
            Array.Copy(displacement, 6 * panel.K, u, 2 * width, width);
            var forces = registry.For(panel).Recover(panel, Pos(panel.J) - Pos(panel.I), Pos(panel.K) - Pos(panel.I), u);
            shells.Add(new(owner, panel.Id, forces.F11, forces.F22, forces.F12,
                forces.M11, forces.M22, forces.M12, forces.V13, forces.V23));
        }
        for (int index = 0; index < model.Quads.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var quad = model.Quads[index];
            var surface = surfaces[model.Panels.Length + index];
            int[] corners = [quad.I, quad.J, quad.K, quad.L];
            int width = quad.Bending == 0 ? 3 : 6;
            var u = new double[4 * width];
            for (int i = 0; i < 4; i++) Array.Copy(displacement, 6 * corners[i], u, i * width, width);
            var forces = registry.Quad.Recover(quad, [.. corners.Select(Pos)], u);
            shells.Add(new(new(MemberFamily.Shell, surface?.Label ?? quad.Id, surface?.Story ?? model.Nodes[quad.I].Story), quad.Id,
                forces.F11, forces.F22, forces.F12, forces.M11, forces.M22, forces.M12, forces.V13, forces.V23));
        }
        return new(stations.ToImmutable(), shells.ToImmutable());
    }
}
