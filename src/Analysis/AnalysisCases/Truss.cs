using Structural.Analysis.Elements;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using Structural.Core.Numerics;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Solves the small truss format with the same elements, equation map and factor as buildings.</summary>
public sealed class Truss : ISolver
{
    public Result Solve(Structure model, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        model.Check();
        if (model.Bars.Length == 0) throw new InvalidDataException("Add at least one bar.");
        var joints = model.Joints;
        var index = joints.Select((j, i) => (j.Id, i)).ToDictionary(t => t.Id, t => t.i);
        var bars = new List<TrussElement>();
        foreach (var bar in model.Bars)
        {
            token.ThrowIfCancellationRequested();
            var (a, b) = (joints[index[bar.I]], joints[index[bar.J]]);
            bars.Add(new(bar.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), index[bar.I], index[bar.J], new(b.X - a.X, b.Y - a.Y, b.Z - a.Z), bar.E * bar.Area));
        }
        const int noRotation = 0b111000;
        var dofs = DofMap.Create(DofMap.Number(joints.Select(j => noRotation | (j.UX ? 1 : 0) | (j.UY ? 2 : 0) | (j.UZ ? 4 : 0))));
        var k = new Sparse(dofs.Size);
        foreach (var part in bars.Select(ElementPart.Form)) dofs.Assemble(k, part.Dofs, part.Stiffness);
        double[] applied = [.. joints.SelectMany(j => new[] { j.Fx, j.Fy, j.Fz, 0, 0, 0 })];
        var u = dofs.Expand(k.Factorize(token).Solve(dofs.Project(applied)));
        double[] reaction = [.. applied.Select(v => -v)];
        double[] axial = [.. bars.Select(b => b.Axial(u))];
        for (int i = 0; i < axial.Length; i++) bars[i].AddForces(axial[i], reaction);
        double error = dofs.Project(reaction).Select(Math.Abs).DefaultIfEmpty().Max();
        for (int i = 0; i < reaction.Length; i++)
        {
            if (dofs.IsActive(i)) reaction[i] = 0;
        }
        if (!reaction.All(double.IsFinite) || !double.IsFinite(error) || error > 1e-8 * Math.Max(1, applied.Max(Math.Abs)))
        {
            throw new ArithmeticException($"Equilibrium failed ({error} N)");
        }
        static double[] Three(double[] six) => [.. six.Where((_, i) => i % 6 < 3)];
        return new(Three(u), Three(reaction), axial, error);
    }
}
