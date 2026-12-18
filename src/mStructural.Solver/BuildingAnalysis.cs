namespace Structural;

public record FrameAction(string Member, double[] Local);
public record Mode(double Period, double[] Participation, double Residual, double[] Shape);
public record StoryStability(double GravityFactor, double[] Shape, double Residual);
public record BuildingResult(double WeightN, double[] MassKg, double[] U, double[] Reactions, double[] Base, double ResidualN, Mode[] Modes, FrameAction[] Actions, StoryStability? Stability = null);
public interface IBuildingSolver { BuildingResult Solve(Building building, int modes, CancellationToken token = default, bool storyPDelta = false, bool stability = false); }
public sealed class BuildingAnalysis : IBuildingSolver
{
    public BuildingResult Solve(Building building, int modes, CancellationToken token = default, bool storyPDelta = false, bool stability = false)
    {
        token.ThrowIfCancellationRequested();
        var nodes = building.Nodes;
        if (nodes.IsDefaultOrEmpty || building.Frames.IsDefault || building.Panels.IsDefault ||
        nodes.Any(j => !double.IsFinite(j.Position.Length())) || building.Frames.Length + building.Panels.Length == 0) throw new InvalidDataException("Invalid building snapshot.");
        int n = nodes.Length * 6, free = 0;
        var eq = new int[n];
        for (int i = 0; i < n; i++)
        {
            int mask = nodes[i / 6].Restraints;
            if (mask < 0 || mask > 63) throw new InvalidDataException("Invalid DOF mask.");
            eq[i] = (mask & (1 << (i % 6))) == 0 ? free++ : -1;
        }
        var k = new Sparse(free);
        var parts = new List<(int[] ids, double[,] matrix)>();
        var weights = new double[nodes.Length];
        void Add(int[] joints, double[,] element, double weight)
        {
            token.ThrowIfCancellationRequested();
            if (!double.IsFinite(weight)) throw new InvalidDataException("Invalid weight.");
            int width = element.GetLength(0) / joints.Length;
            var ids = joints.SelectMany(j => Enumerable.Range(6 * j, width)).ToArray();
            foreach (int j in joints) weights[j] += weight / joints.Length;
            parts.Add((ids, element));
            for (int i = 0; i < ids.Length; i++) for (int j = 0; j <= i; j++)
            {
                int r = eq[ids[i]], s = eq[ids[j]];
                if (r >= 0 && s >= 0) k.Add(r, s, element[i, j]);
            }
        }
        V3 Pos(int i) => nodes[i].Position;
        foreach (var f in building.Frames)
        {
            var span = Pos(f.J) - Pos(f.I);
            Add([f.I, f.J], Elements.Beam(span, f.Material, f.Width, f.Depth), f.Material.WeightDensity * f.Width * f.Depth * span.Length());
        }
        foreach (var p in building.Panels)
        {
            var a = Pos(p.J) - Pos(p.I); var b = Pos(p.K) - Pos(p.I);
            Add([p.I, p.J, p.K], Elements.Membrane(a, b, p.Material, p.Thickness), a.Cross(b).Length() * .5 * p.Thickness * p.Material.WeightDensity);
        }
        // Each drift row contributes -P/h times its outer product, including restrained coordinates.
        var drifts = new List<(int[] ids, double[] values, double coefficient)>();
        var elastic = stability ? k.Factorize(token) : null;
        if (storyPDelta || stability)
        {
            var levels = Enumerable.Range(0, nodes.Length).GroupBy(i => Pos(i).Z).OrderBy(g => g.Key).ToArray();
            if (levels.Length < 2 || levels.Any(g => g.Sum(i => weights[i]) <= 0)) throw new InvalidDataException("Story drift requires mass at each elevation.");
            double load = 0;
            for (int j = levels.Length - 1; j > 0; j--)
            {
                var upper = levels[j]; var lower = levels[j - 1];
                double a = upper.Sum(i => weights[i]), b = lower.Sum(i => weights[i]);
                load += a;
                double coefficient = -load / (upper.Key - lower.Key);
                var ids = upper.Concat(lower).ToArray();
                if (ids.Length > 128) throw new NotSupportedException("Story drift limited to 128 joints across adjacent stories.");
                var values = upper.Select(i => weights[i] / a).Concat(lower.Select(i => -weights[i] / b)).ToArray();
                for (int axis = 0; axis < 2; axis++)
                {
                    var dofs = ids.Select(i => 6 * i + axis).ToArray();
                    drifts.Add((dofs, values, coefficient));
                    for (int i = 0; i < ids.Length; i++) for (int l = 0; l <= i; l++)
                    {
                        int row = eq[dofs[i]], col = eq[dofs[l]];
                        if (storyPDelta && row >= 0 && col >= 0) k.Add(row, col, coefficient * values[i] * values[l]);
                    }
                }
            }
        }
        double[] Internal(double[] u)
        {
            var force = new double[n];
            foreach (var (ids, matrix) in parts)
                for (int i = 0; i < ids.Length; i++) for (int j = 0; j < ids.Length; j++) force[ids[i]] += matrix[i, j] * u[ids[j]];
            if (storyPDelta) foreach (var (ids, values, coefficient) in drifts)
            {
                double drift = ids.Select((id, i) => u[id] * values[i]).Sum();
                for (int i = 0; i < ids.Length; i++) force[ids[i]] += coefficient * values[i] * drift;
            }
            return force;
        }
        var factor = !storyPDelta && elastic != null ? elastic : k.Factorize(token);
        StoryStability Critical()
        {
            // Power iteration in story drift coordinates on B K^-1 B^T, for the unsoftened system.
            var rng = new Random(145);
            var q = drifts.Select(_ => rng.NextDouble() - .5).ToArray();
            for (int it = 0; it < 500; it++)
            {
                token.ThrowIfCancellationRequested();
                double norm = Math.Sqrt(q.Sum(x => x * x));
                if (!(norm > 0 && double.IsFinite(norm))) throw new ArithmeticException("No active story drift.");
                var load = new double[free];
                for (int i = 0; i < q.Length; i++)
                {
                    q[i] /= norm;
                    var (ids, v, c) = drifts[i];
                    for (int j = 0; j < ids.Length; j++) if (eq[ids[j]] >= 0) load[eq[ids[j]]] += Math.Sqrt(-c) * v[j] * q[i];
                }
                var shape = Expand(elastic!.Solve(load));
                var y = drifts.Select(d => Math.Sqrt(-d.coefficient) * d.ids.Select((id, i) => d.values[i] * shape[id]).Sum()).ToArray();
                double mu = q.Zip(y, (x, z) => x * z).Sum();
                double error = Math.Sqrt(q.Zip(y, (x, z) => Math.Pow(z - mu * x, 2)).Sum()) / mu;
                if (mu > 0 && error < 1e-9) return new(1 / mu, shape, error);
                q = y;
            }
            throw new ArithmeticException("Story stability did not converge.");
        }
        var mass = weights.Select(w => w / 9.80665).ToArray();
        var rhs = new double[free]; var diagonal = new double[free];
        var influence = new[] { new double[free], new double[free], new double[free] };
        double Center(int axis)
        {
            double sum = 0, total = 0;
            for (int i = 0; i < nodes.Length; i++) if (eq[6 * i + 1 - axis] >= 0) { sum += mass[i] * Pos(i)[axis]; total += mass[i]; }
            return total == 0 ? 0 : sum / total;
        }
        double cx = Center(0), cy = Center(1);
        for (int i = 0; i < n; i++)
        {
            int r = eq[i], d = i % 6, j = i / 6; if (r < 0) continue;
            if (d == 2) rhs[r] = -weights[j];
            if (d > 1) continue;
            diagonal[r] = mass[j]; influence[d][r] = 1;
            influence[2][r] = d == 0 ? cy - Pos(j).Y : Pos(j).X - cx;
        }
        double[] Expand(double[] v) => eq.Select(r => r < 0 ? 0 : v[r]).ToArray();
        var displacement = Expand(factor.Solve(rhs));
        var reactions = Internal(displacement);
        double residual = 0;
        var total = new double[6];
        for (int i = 0; i < n; i++)
        {
            int d = i % 6;
            if (d == 2) reactions[i] += weights[i / 6];
            if (eq[i] >= 0) { residual = Math.Max(residual, Math.Abs(reactions[i])); reactions[i] = 0; }
            total[d] += reactions[i];
        }
        for (int j = 0; j < nodes.Length; j++)
        {
            var moment = Pos(j).Cross(new(reactions[6 * j], reactions[6 * j + 1], reactions[6 * j + 2]));
            for (int i = 0; i < 3; i++) total[3 + i] += moment[i];
        }
        if (!total.All(double.IsFinite) || !(residual <= 1e-8 * Math.Max(1, weights.Sum()))) throw new ArithmeticException("Gravity equilibrium failed.");
        double Dot(double[] a, double[] b) => a.Select((v, i) => v * b[i] * diagonal[i]).Sum();
        Mode Recover(Eigenpair e)
        {
            var shape = Expand(e.Vector);
            var force = Internal(shape);
            double diff = 0, reference = 0;
            for (int i = 0; i < n; i++) if (eq[i] >= 0)
            {
                double expected = e.Lambda * diagonal[eq[i]] * shape[i];
                diff += Math.Pow(force[i] - expected, 2); reference += expected * expected;
            }
            double error = Math.Sqrt(diff / reference);
            if (!(error < 1e-7 && Math.Abs(Dot(e.Vector, e.Vector) - 1) < 1e-8)) throw new ArithmeticException("Modal residual or normalization failed.");
            var participation = influence.Select(v => Dot(v, v) > 0 ? 100 * Math.Pow(Dot(v, e.Vector), 2) / Dot(v, v) : 0).ToArray();
            return new(2 * Math.PI / Math.Sqrt(e.Lambda), participation, error, shape);
        }
        Mode[] results = modes == 0 ? [] : Eigen.Lowest(factor, diagonal, modes, token).Select(Recover).ToArray();
        var actions = building.Frames.Select((f, index) =>
        {
            var (ids, element) = parts[index];
            var axes = Elements.Axes(Pos(f.J) - Pos(f.I)); var local = new double[12];
            for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++) for (int d = 0; d < 3; d++)
                local[i] += axes[i % 3][d] * element[i - i % 3 + d, j] * displacement[ids[j]];
            return new FrameAction(f.Id, local);
        }).ToArray();
        return new(weights.Sum(), mass, displacement, reactions, total, residual, results, actions, stability ? Critical() : null);
    }
}
