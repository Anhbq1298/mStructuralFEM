using Structural.Analysis.Elements;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Collects the nodal loads of one request: weight, floor line loads and joint loads.</summary>
internal static class LoadAssembler
{
    public static double[] Build(StructuralSystem system, double[] weights, AnalysisRequest request, CancellationToken token)
    {
        var nodes = system.Building.Nodes;
        var applied = new double[6 * nodes.Length];
        for (int j = 0; j < nodes.Length; j++) applied[6 * j + 2] = -weights[j];
        foreach (var load in request.Loads.IsDefault ? [] : request.Loads)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)load.Node >= nodes.Length) throw new InvalidDataException("MS1603 Missing load node.");
            double[] values = [load.Fx, load.Fy, load.Fz, load.Mx, load.My, load.Mz];
            for (int axis = 0; axis < 6; axis++) applied[6 * load.Node + axis] += values[axis];
        }
        foreach (var part in system.Parts) (part.Element as IFloorLoadElement)?.AddEndMoments(request.Gravity, applied);
        for (int d = 0; d < applied.Length; d++)
        {
            if (!double.IsFinite(applied[d]) || applied[d] != 0 && !system.Dofs.IsActive(d) &&
                (nodes[d / 6].Restraints & (1 << (d % 6))) == 0)
            {
                throw new InvalidDataException("MS1603 Invalid load or excluded equation.");
            }
        }
        return applied;
    }
}
