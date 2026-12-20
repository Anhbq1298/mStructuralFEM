using Structural.Analysis.Elements;
using Structural.Core.Domain;
using Structural.Core.Numerics;
using Structural.Core.Units;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Forms every element and assembles stiffness and mass. It knows no element type.</summary>
internal static class SystemAssembler
{
    public static StructuralSystem Build(Building building, ElementCatalog catalog, CancellationToken token)
    {
        var nodes = building.Nodes;
        if (nodes.IsDefaultOrEmpty || building.Frames.IsDefault || building.Panels.IsDefault ||
            nodes.Any(j => !double.IsFinite(j.Position.Length())) || !building.Elements().Any())
        {
            throw new InvalidDataException("Invalid building snapshot.");
        }
        var prepared = building.Input;
        int[] equations = DofMap.Number(nodes.Select(n => n.Restraints));
        if (prepared != null) equations = [.. prepared.Equations];

        var parts = new List<ElementPart>();
        var weights = new double[nodes.Length];
        foreach (var record in building.Elements())
        {
            token.ThrowIfCancellationRequested();
            var element = catalog.Create(record, i => nodes[i].Position);
            parts.Add(ElementPart.Form(element));
            if (element is not IWeightedElement { Weight: var weight }) continue;
            if (!double.IsFinite(weight)) throw new InvalidDataException("Invalid weight.");
            foreach (int node in element.Nodes) weights[node] += weight / element.Nodes.Count;
        }
        double[] mass = prepared != null ? [.. prepared.Mass] : [.. weights.Select(w => w / SiUnits.StandardGravity)];
        // Lateral mass moves along X and Y only. Added mass can act in every direction.
        var inertia = new double[6 * nodes.Length];
        for (int i = 0; i < nodes.Length; i++) inertia[6 * i] = inertia[6 * i + 1] = mass[i];
        foreach (var (node, added) in building.JointMasses)
        {
            var values = added.Components();
            for (int c = 0; c < 6; c++) inertia[6 * node + c] += values[c];
        }
        var dofs = DofMap.Create(building, equations, inertia, token);
        var k = new Sparse(dofs.Size);
        foreach (var part in parts)
        {
            token.ThrowIfCancellationRequested();
            dofs.Assemble(k, part.Dofs, part.Stiffness);
        }
        var correction = new double[6 * nodes.Length];
        if (prepared != null)
        {
            foreach (int d in prepared.StabilizedDofs)
            {
                int r = equations[d];
                correction[d] = prepared.DiagonalRatio * Math.Max(k.Diagonal(r), 1);
                k.Add(r, r, correction[d]);
            }
            weights = [.. prepared.GravityZ.Select(f => -f)];
        }
        return new(building, [.. parts], dofs, k, mass, inertia, weights, correction);
    }
}
