using Structural.Analysis.Elements;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using Structural.Core.Numerics;
using Structural.Core.Units;
using FrameElements = Structural.Analysis.Elements.Elements;

namespace Structural.Analysis.AnalysisCases;

public sealed class BuildingAnalysis : IBuildingSolver
{
    private readonly ElementRegistry registry;

    public BuildingAnalysis() : this(ElementRegistry.Default) { }

    public BuildingAnalysis(ElementRegistry registry)
    {
        this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    public BuildingResult Solve(Building building, int modes, CancellationToken token = default, bool storyPDelta = false, bool stability = false) =>
        Solve(building, new AnalysisRequest(modes, storyPDelta ? Tangent.StoryMass : Tangent.Elastic,
            stability ? StabilityCheck.StorySway : StabilityCheck.None), token);

    public BuildingResult Solve(Building building, AnalysisRequest request, CancellationToken token = default)
    {
        int modes = request.Modes;
        if (!Enum.IsDefined(request.Stiffness) || !Enum.IsDefined(request.Stability) ||
            !double.IsFinite(request.Gravity) || modes < 0)
        {
            throw new InvalidDataException("MS1603 Invalid analysis request.");
        }
        token.ThrowIfCancellationRequested();
        var nodes = building.Nodes;
        if (nodes.IsDefaultOrEmpty || building.Frames.IsDefault || building.Panels.IsDefault ||
        nodes.Any(j => !double.IsFinite(j.Position.Length())) || building.Frames.Length + building.Panels.Length + building.Quads.Length == 0) throw new InvalidDataException("Invalid building snapshot.");
        int n = nodes.Length * 6, free = 0;
        var eq = new int[n];
        for (int i = 0; i < n; i++)
        {
            int mask = nodes[i / 6].Restraints;
            if (mask < 0 || mask > 63) throw new InvalidDataException("Invalid DOF mask.");
            eq[i] = (mask & (1 << (i % 6))) == 0 ? free++ : -1;
        }
        var prepared = building.Input;
        if (prepared != null)
        {
            eq = prepared.Equations.ToArray();
            free = eq.Count(r => r >= 0);
        }
        var k = building.Diaphragms.IsDefaultOrEmpty ? new Sparse(free) : null;
        var parts = new List<(int[] ids, double[,] matrix)>();
        var weights = new double[nodes.Length];
        void Add(int[] joints, double[,] element, int width, double weight)
        {
            token.ThrowIfCancellationRequested();
            if (!double.IsFinite(weight)) throw new InvalidDataException("Invalid weight.");
            int size = width * joints.Length;
            if (element.GetLength(0) != size || element.GetLength(1) != size)
            {
                throw new InvalidDataException("Unexpected formulation matrix size.");
            }
            var ids = joints.SelectMany(j => Enumerable.Range(6 * j, width)).ToArray();
            foreach (int j in joints) weights[j] += weight / joints.Length;
            parts.Add((ids, element));
            if (k == null) return;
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
            Add([f.I, f.J], registry.Frame.Matrix(f, span), 6, f.Material.WeightDensity * f.Width * f.Depth * span.Length());
        }
        foreach (var p in building.Panels)
        {
            var a = Pos(p.J) - Pos(p.I); var b = Pos(p.K) - Pos(p.I);
            Add([p.I, p.J, p.K], registry.For(p).Matrix(p, a, b), p.Bending == 0 ? 3 : 6, a.Cross(b).Length() * .5 * p.Thickness * p.Material.WeightDensity);
        }
        foreach (var q in building.Quads)
        {
            V3[] corners = [Pos(q.I), Pos(q.J), Pos(q.K), Pos(q.L)];
            Add([q.I, q.J, q.K, q.L], registry.Quad.Matrix(q, corners), q.Bending == 0 ? 3 : 6,
                Quad4Shell.Shares(corners).Sum() * q.Thickness * q.Material.WeightDensity);
        }
        var mass = prepared?.Mass.ToArray() ?? weights.Select(w => w / SiUnits.StandardGravity).ToArray();
        DiaphragmMap? map = null;
        if (k == null)
        {
            map = new(building, eq, mass, token);
            free = map.Size;
            k = new Sparse(free);
            foreach (var (ids, element) in parts)
            {
                token.ThrowIfCancellationRequested();
                map.Assemble(k, ids, element);
            }
        }
        var correction = new double[n];
        if (prepared != null)
        {
            foreach (int d in prepared.StabilizedDofs)
            {
                int r = eq[d];
                correction[d] = prepared.DiagonalRatio * Math.Max(k.Diagonal(r), 1);
                k.Add(r, r, correction[d]);
            }
            weights = prepared.GravityZ.Select(f => -f).ToArray();
        }
        var applied = new double[n];
        for (int j = 0; j < nodes.Length; j++)
        {
            weights[j] *= request.Gravity;
            applied[6 * j + 2] = -weights[j];
        }
        if (!request.Loads.IsDefault)
        {
            foreach (var load in request.Loads)
            {
                token.ThrowIfCancellationRequested();
                if ((uint)load.Node >= nodes.Length) throw new InvalidDataException("MS1603 Missing load node.");
                double[] values = [load.Fx, load.Fy, load.Fz, load.Mx, load.My, load.Mz];
                for (int axis = 0; axis < 6; axis++) applied[6 * load.Node + axis] += values[axis];
            }
        }
        foreach (var frame in building.Frames)
        {
            if (frame.FloorLoadNPerM == 0) continue;
            var span = Pos(frame.J) - Pos(frame.I);
            double moment = frame.FloorLoadNPerM * request.Gravity * span.Dot(span) / 12;
            var axis = FrameElements.Axes(span)[2];
            for (int d = 0; d < 3; d++)
            {
                applied[6 * frame.I + 3 + d] -= moment * axis[d];
                applied[6 * frame.J + 3 + d] += moment * axis[d];
            }
        }
        for (int d = 0; d < n; d++)
        {
            if (!double.IsFinite(applied[d]) || applied[d] != 0 && eq[d] < 0 &&
                (nodes[d / 6].Restraints & (1 << (d % 6))) == 0)
            {
                throw new InvalidDataException("MS1603 Invalid load or excluded equation.");
            }
        }
        // Each drift row contributes -P/h times its outer product, including restrained coordinates.
        var drifts = new List<(int[] ids, double[] values, double coefficient)>();
        // Models without an automatic mesh keep the given order, so their stored results do not change.
        ILinearFactor elastic = building.Quads.IsDefaultOrEmpty ? k.Factorize(token) : k.FactorizeReduced(0, token);
        if (request.Stiffness == Tangent.StoryMass || request.Stability == StabilityCheck.StorySway)
        {
            var stations = prepared == null ? nodes.Select(j => j.Position.Z).Distinct().Order().ToArray() : prepared.Stories.Select(s => s.Elevation).ToArray();
            var levels = Enumerable.Range(0, nodes.Length).Where(i => mass[i] > 0 || Math.Abs(Pos(i).Z - stations[0]) < .0005).GroupBy(i => stations.MinBy(z => Math.Abs(Pos(i).Z - z))).OrderBy(g => g.Key).ToArray();
            if (levels.Length < 2 || levels.Skip(1).Any(g => g.Sum(i => mass[i]) <= 0)) throw new InvalidDataException("Story drift requires mass at each elevation.");
            double load = 0;
            for (int j = levels.Length - 1; j > 0; j--)
            {
                var upper = levels[j]; var lower = levels[j - 1];
                double a = upper.Sum(i => mass[i]), b = lower.Sum(i => mass[i]);
                load += a * SiUnits.StandardGravity;
                double coefficient = -load / (upper.Key - lower.Key);
                var ids = upper.Concat(lower).ToArray();

                var values = upper.Select(i => mass[i] / a).Concat(lower.Select(i => b > 0 ? -mass[i] / b : -1d / lower.Count())).ToArray();
                for (int axis = 0; axis < 2; axis++)
                {
                    var dofs = ids.Select(i => 6 * i + axis).ToArray();
                    drifts.Add((dofs, values, coefficient));

                }
            }
        }
        double[] Internal(double[] u)
        {
            var force = new double[n];
            foreach (var (ids, matrix) in parts)
                for (int i = 0; i < ids.Length; i++) for (int j = 0; j < ids.Length; j++) force[ids[i]] += matrix[i, j] * u[ids[j]];
            if (request.Stiffness == Tangent.StoryMass) foreach (var (ids, values, coefficient) in drifts)
            {
                double drift = ids.Select((id, i) => u[id] * values[i]).Sum();
                for (int i = 0; i < ids.Length; i++) force[ids[i]] += coefficient * values[i] * drift;
            }
            for (int i = 0; i < n; i++) force[i] += correction[i] * u[i];
            return force;
        }
        ILinearFactor factor = elastic;
        if (request.Stiffness == Tangent.StoryMass)
        {
            var rows = drifts.Select(d => map?.Drift(d.ids, d.values, Math.Sqrt(-d.coefficient)) ??
                d.ids.Select((id, i) => (eq[id], d.values[i] * Math.Sqrt(-d.coefficient)))
                    .Where(x => x.Item1 >= 0).ToArray()).ToArray();
            factor = new DriftFactor(elastic, free, rows, token);
        }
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
                    if (map != null)
                    {
                        foreach (var (index, value) in map.Drift(ids, v, Math.Sqrt(-c))) load[index] += value * q[i];
                        continue;
                    }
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

        var rhs = new double[free]; var diagonal = new double[free];
        var influence = new[] { new double[free], new double[free], new double[free] };
        double Center(int axis)
        {
            double sum = 0, total = 0;
            for (int i = 0; i < nodes.Length; i++) if (eq[6 * i + 1 - axis] >= 0) { sum += mass[i] * Pos(i)[axis]; total += mass[i]; }
            return total == 0 ? 0 : sum / total;
        }
        double cx = Center(0), cy = Center(1);
        if (map != null)
        {
            rhs = map.Project(applied);
            map.Mass(building, mass, diagonal, influence, cx, cy);
        }
        else
        {
            for (int i = 0; i < n; i++)
            {
                int r = eq[i], d = i % 6, j = i / 6;
                if (r < 0) continue;
                rhs[r] = applied[i];
                if (d > 1) continue;
                diagonal[r] = mass[j];
                influence[d][r] = 1;
                influence[2][r] = d == 0 ? cy - Pos(j).Y : Pos(j).X - cx;
            }
        }
        double[] Expand(double[] v) => map?.Expand(v) ?? eq.Select(r => r < 0 ? 0 : v[r]).ToArray();
        var displacement = Expand(factor.Solve(rhs));
        var reactions = Internal(displacement);
        for (int i = 0; i < n; i++)
        {
            if (applied[i] != 0) reactions[i] -= applied[i];
        }
        double residual = map == null ? 0 : map.Project(reactions).Select(Math.Abs).DefaultIfEmpty().Max();
        var total = new double[6];
        for (int i = 0; i < n; i++)
        {
            int d = i % 6;
            if (eq[i] < 0 && (nodes[i / 6].Restraints & (1 << d)) == 0) reactions[i] = 0;
            if (eq[i] >= 0)
            {
                if (map == null) residual = Math.Max(residual, Math.Abs(reactions[i]));
                reactions[i] = 0;
            }
            total[d] += reactions[i];
        }
        for (int j = 0; j < nodes.Length; j++)
        {
            var moment = Pos(j).Cross(new(reactions[6 * j], reactions[6 * j + 1], reactions[6 * j + 2]));
            for (int i = 0; i < 3; i++) total[3 + i] += moment[i];
        }
        if (!total.All(double.IsFinite) || !(residual <= 1e-8 * Math.Max(1, applied.Sum(Math.Abs)))) throw new ArithmeticException($"Static equilibrium failed {residual}.");
        double Dot(double[] a, double[] b) => a.Select((v, i) => v * b[i] * diagonal[i]).Sum();
        Mode Recover(Eigenpair e)
        {
            var shape = Expand(e.Vector);
            var force = Internal(shape);
            double diff = 0, reference = 0;
            if (map != null)
            {
                var projected = map.Project(force);
                for (int r = 0; r < free; r++)
                {
                    double expected = e.Lambda * diagonal[r] * e.Vector[r];
                    diff += Math.Pow(projected[r] - expected, 2);
                    reference += expected * expected;
                }
            }
            else for (int i = 0; i < n; i++) if (eq[i] >= 0)
            {
                double expected = e.Lambda * diagonal[eq[i]] * shape[i];
                diff += Math.Pow(force[i] - expected, 2); reference += expected * expected;
            }
            double error = Math.Sqrt(diff / reference);
            if (!(error < 1e-7 && Math.Abs(Dot(e.Vector, e.Vector) - 1) < 1e-8)) throw new ArithmeticException($"Modal residual or normalization failed {error}.");
            var participation = influence.Select(v => Dot(v, v) > 0 ? 100 * Math.Pow(Dot(v, e.Vector), 2) / Dot(v, v) : 0).ToArray();
            return new(2 * Math.PI / Math.Sqrt(e.Lambda), participation, error, shape);
        }
        Mode[] results = modes == 0 ? [] : Eigen.Lowest(factor, diagonal, modes, token).Select(Recover).ToArray();
        var actions = building.Frames.Select((f, index) =>
        {
            token.ThrowIfCancellationRequested();
            var (ids, element) = parts[index];
            var axes = FrameElements.Axes(Pos(f.J) - Pos(f.I), f.Factors?.Angle ?? 0); var local = new double[12];
            for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++) for (int d = 0; d < 3; d++)
                local[i] += axes[i % 3][d] * element[i - i % 3 + d, j] * displacement[ids[j]];
            if (f.FloorLoadNPerM != 0)
            {
                double length = (Pos(f.J) - Pos(f.I)).Length();
                double shear = f.FloorLoadNPerM * request.Gravity * length / 2;
                local[1] += shear;
                local[7] += shear;
                local[5] += shear * length / 6;
                local[11] -= shear * length / 6;
            }
            return new FrameAction(f.Id, local);
        }).ToArray();
        return new(weights.Sum(), mass, displacement, reactions, total, residual, results, actions, request.Stability == StabilityCheck.StorySway ? Critical() : null)
        {
            Store = Recovery.Build(building, actions, displacement, registry, request.Gravity, token)
        };
    }
}
