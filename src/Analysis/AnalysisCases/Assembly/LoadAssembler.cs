using Structural.Analysis.Elements;
using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Collects the loads of one request: weight, joint loads, loads on frames and prescribed movements.</summary>
internal static class LoadAssembler
{
    public static AppliedLoads Build(StructuralSystem system, double[] weights, AnalysisRequest request, CancellationToken token)
    {
        var building = system.Building;
        var nodes = building.Nodes;
        var applied = new double[6 * nodes.Length];
        for (int j = 0; j < nodes.Length; j++) applied[6 * j + 2] = -weights[j];
        foreach (var load in request.Loads.IsDefault ? [] : request.Loads)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)load.Node >= nodes.Length) throw new InvalidDataException("MS1603 Missing load node.");
            double[] values = [load.Fx, load.Fy, load.Fz, load.Mx, load.My, load.Mz];
            for (int axis = 0; axis < 6; axis++) applied[6 * load.Node + axis] += values[axis];
        }
        FrameLoad[] carried = request.Gravity == 0 ? [] : [.. building.OwnSpans.Concat(building.WeightSpans).Select(l => l.Scale(request.Gravity))];
        // The nodal weights already hold these loads as simple spans.
        foreach (var load in carried)
        {
            var part = Part(system, load);
            Add(applied, part.Dofs, FrameSpan.Static(load, (system.Position(part.Element.Nodes[1]) - system.Position(part.Element.Nodes[0])).Length()), -1);
        }
        var frames = carried.Concat(request.Frames.IsDefault ? [] : request.Frames).ToLookup(l => l.Frame);
        foreach (var group in frames)
        {
            token.ThrowIfCancellationRequested();
            var part = Part(system, group.First());
            Add(applied, part.Dofs, ((IFrameLoadElement)part.Element).NodalLoads([.. group]), 1);
        }
        for (int d = 0; d < applied.Length; d++)
        {
            if (!double.IsFinite(applied[d]) || applied[d] != 0 && !system.Dofs.IsActive(d) &&
                (nodes[d / 6].Restraints & (1 << (d % 6))) == 0)
            {
                throw new InvalidDataException("MS1603 Invalid load or excluded equation.");
            }
        }
        return new(applied, frames, Movements(system, request));
    }

    private static ElementPart Part(StructuralSystem system, FrameLoad load)
    {
        if ((uint)load.Frame >= system.Building.Frames.Length || system.Parts[load.Frame] is not { Element: IFrameLoadElement } part)
        {
            throw new InvalidDataException("MS1603 A load needs a frame element that carries loads between its joints.");
        }
        return part;
    }

    private static void Add(double[] applied, int[] dofs, double[] values, double sign)
    {
        for (int i = 0; i < dofs.Length; i++) applied[dofs[i]] += sign * values[i];
    }

    private static double[] Movements(StructuralSystem system, AnalysisRequest request)
    {
        var nodes = system.Building.Nodes;
        var movement = new double[6 * nodes.Length];
        foreach (var move in request.Movements.IsDefault ? [] : request.Movements)
        {
            if ((uint)move.Node >= nodes.Length) throw new InvalidDataException("MS1603 Missing node for a prescribed movement.");
            for (int c = 0; c < 6; c++)
            {
                if (move[c] == 0) continue;
                if (!double.IsFinite(move[c]) || (nodes[move.Node].Restraints & (1 << c)) == 0)
                {
                    throw new InvalidDataException($"MS1603 Joint {nodes[move.Node].Point} can have a prescribed movement only where it is restrained.");
                }
                movement[6 * move.Node + c] += move[c];
            }
        }
        return movement;
    }
}
