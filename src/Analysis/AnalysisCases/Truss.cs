using Structural.Analysis.Results;
using Structural.Core.Domain;
using Structural.Core.Numerics;
namespace Structural.Analysis.AnalysisCases;

public interface ISolver { Result Solve(Structure model, CancellationToken token = default); }
public sealed class Truss : ISolver
{
    public Result Solve(Structure model, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        model.Check();
        if (model.Bars.Length == 0) throw new InvalidDataException("Add at least one bar.");
        var joints = model.Joints;
        var index = joints.Select((j, i) => (j.Id, i)).ToDictionary(t => t.Id, t => t.i);
        int n = 0;
        var eq = joints.SelectMany(j => new[] { j.UX, j.UY, j.UZ }).Select(fixedDof => fixedDof ? -1 : n++).ToArray();
        var f = joints.SelectMany(j => new[] { j.Fx, j.Fy, j.Fz }).ToArray();
        var matrix = new Sparse(n);
        var members = new List<(int[] dofs, double[] t, double stiffness)>();
        foreach (var bar in model.Bars)
        {
            token.ThrowIfCancellationRequested();
            int i = index[bar.I], j = index[bar.J];
            var a = joints[i]; var b = joints[j];
            double x = b.X - a.X, y = b.Y - a.Y, z = b.Z - a.Z;
            double l = Math.Sqrt(x * x + y * y + z * z), k = bar.E * bar.Area / l;
            if (!double.IsFinite(k) || k <= 0) throw new ArithmeticException("Invalid stiffness.");
            double[] t = [-x / l, -y / l, -z / l, x / l, y / l, z / l];
            int[] dofs = [3 * i, 3 * i + 1, 3 * i + 2, 3 * j, 3 * j + 1, 3 * j + 2];
            members.Add((dofs, t, k));
            for (int p = 0; p < 6; p++)
                for (int q = p; q < 6; q++)
                {
                    int r = eq[dofs[p]], s = eq[dofs[q]];
                    if (r >= 0 && s >= 0) matrix.Add(r, s, k * t[p] * t[q]);
                }
        }
        var solution = matrix.Factorize(token).Solve(f.Where((_, i) => eq[i] >= 0).ToArray());
        var u = eq.Select(i => i < 0 ? 0 : solution[i]).ToArray();
        var reaction = f.Select(v => -v).ToArray();
        var axial = new List<double>();
        foreach (var (dofs, t, k) in members)
        {
            double force = k * t.Select((v, i) => v * u[dofs[i]]).Sum();
            axial.Add(force);
            for (int p = 0; p < 6; p++) reaction[dofs[p]] += t[p] * force;
        }
        double error = 0;
        for (int i = 0; i < f.Length; i++) if (eq[i] >= 0)
        {
            error = Math.Max(error, Math.Abs(reaction[i])); reaction[i] = 0;
        }
        if (!reaction.All(double.IsFinite) || !double.IsFinite(error) || error > 1e-8 * Math.Max(1, f.Max(v => Math.Abs(v)))) throw new ArithmeticException($"Equilibrium failed ({error} N)");
        return new(u, reaction, axial.ToArray(), error);
    }
}
