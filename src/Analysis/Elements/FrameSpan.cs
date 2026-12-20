using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>
/// Loads between the ends of a frame element. The end forces of the element with fixed nodes make the complementary energy
/// stationary, with the same sections, flexible lengths and end springs as the stiffness. A released component is a condition.
/// </summary>
public sealed class FrameSpan
{
    private const int Size = 6;
    private readonly Frame record;
    private readonly double length;
    private readonly V3[] axes;
    private readonly V3 arm;

    public FrameSpan(Frame record, V3 span)
    {
        this.record = record;
        length = span.Length();
        axes = Elements.Axes(span, record.Factors?.Angle ?? 0);
        arm = AssignedFrame.Arm(record, false) with { X = 0 };
    }

    public (V3 Force, V3 Moment) Before(double distance, bool after, IReadOnlyList<FrameLoad> loads) =>
        Sum(distance, after, arm with { X = distance }, loads);

    public double[] NodalLoads(IReadOnlyList<FrameLoad> loads)
    {
        foreach (var load in loads)
        {
            if (!(load.From >= 0 && load.From <= load.To && load.To <= length * (1 + 1e-9)) ||
                !double.IsFinite(load.Start.Length() + load.End.Length()))
            {
                throw new InvalidDataException($"MS1603 Invalid load position or value on frame {record.Id}.");
            }
        }
        var r = FixedStart(loads);
        var force = new V3(r[0], r[1], r[2]);
        var moment = new V3(r[3], r[4], r[5]);
        var (total, turning) = Sum(length, true, new(length, 0, 0), loads);
        // The nodes receive the opposite of what holds the element.
        return Global(force * -1, moment * -1, force + total, moment + new V3(-length, 0, 0).Cross(force) + turning);
    }

    /// <summary>Forces and moments on the two nodes, for loads on a simply supported span without stiffness.</summary>
    public static double[] Static(FrameLoad load, double length)
    {
        if (load.Moment) throw new InvalidDataException("MS1603 A weight cannot be a moment.");
        var nodal = new double[12];
        void Add(V3 force, double at)
        {
            for (int d = 0; d < 3; d++)
            {
                nodal[d] += force[d] * (1 - at / length);
                nodal[6 + d] += force[d] * at / length;
            }
        }
        foreach (var (at, weight, value) in Points(load, load.To)) Add(value * weight, at);
        return nodal;
    }

    private V3 Local(V3 v) => new(axes[0].Dot(v), axes[1].Dot(v), axes[2].Dot(v));

    private double[] Global(params ReadOnlySpan<V3> local)
    {
        var values = new double[3 * local.Length];
        for (int i = 0; i < local.Length; i++)
        {
            var v = axes[0] * local[i].X + axes[1] * local[i].Y + axes[2] * local[i].Z;
            for (int d = 0; d < 3; d++) values[3 * i + d] = v[d];
        }
        return values;
    }

    // Two Gauss points integrate the linear load and its moment exactly.
    private static IEnumerable<(double At, double Weight, V3 Value)> Points(FrameLoad load, double end)
    {
        if (load.IsPoint)
        {
            yield return (load.From, 1, load.Start);
            yield break;
        }
        double reach = end - load.From;
        foreach (double s in new[] { 0.5 - Math.Sqrt(1d / 12), 0.5 + Math.Sqrt(1d / 12) })
        {
            double at = load.From + s * reach;
            yield return (at, reach / 2, load.Start + (load.End - load.Start) * ((at - load.From) / (load.To - load.From)));
        }
    }

    private (V3 Force, V3 Moment) Sum(double distance, bool after, V3 centre, IReadOnlyList<FrameLoad> loads)
    {
        var force = default(V3);
        var moment = default(V3);
        foreach (var load in loads)
        {
            if (load.IsPoint ? after ? load.From > distance : load.From >= distance : load.From >= distance) continue;
            foreach (var (at, weight, value) in Points(load, Math.Min(load.To, distance)))
            {
                var part = Local(value) * weight;
                if (load.Moment)
                {
                    moment += part;
                    continue;
                }
                force += part;
                moment += (new V3(at, 0, 0) - centre).Cross(part);
            }
        }
        return (force, moment);
    }

    /// <summary>Section forces in the order N, V2, V3, T, M2, M3 for the forces at the first node, and the part of the loads.</summary>
    private (double[,] Unit, double[] Own) Section(double distance, IReadOnlyList<FrameLoad> loads)
    {
        var centre = arm with { X = distance };
        var unit = new double[Size, Size];
        for (int j = 0; j < 3; j++)
        {
            var e = new V3(j == 0 ? 1 : 0, j == 1 ? 1 : 0, j == 2 ? 1 : 0);
            var turn = centre.Cross(e);
            unit[j, j] = unit[3 + j, 3 + j] = -1;
            for (int i = 0; i < 3; i++) unit[3 + i, j] = turn[i];
        }
        var (force, moment) = Before(distance, false, loads);
        return (unit, [-force.X, -force.Y, -force.Z, -moment.X, -moment.Y, -moment.Z]);
    }

    private double[] FixedStart(IReadOnlyList<FrameLoad> loads)
    {
        var f = record.Factors ?? new();
        var settings = record.Assignments ?? new();
        var offsets = settings.Offsets;
        double area = record.Width * record.Depth;
        double ea = record.Material.E * area;
        double ga = record.Material.E / (2 * (1 + record.Material.Nu)) * area * (5d / 6);
        double gj = record.Material.E / (2 * (1 + record.Material.Nu)) * Elements.Torsion(record.Width, record.Depth);
        double[] flexibility = [1 / (ea * f.Axial), 1 / (ga * f.ShearY), 1 / (ga * f.ShearZ), 1 / (gj * f.Torsion),
            1 / (ea * record.Width * record.Width * f.Iy / 12), 1 / (ea * record.Depth * record.Depth * f.Iz / 12)];
        double begin = offsets.RigidZoneFactor * offsets.I;
        double finish = length - offsets.RigidZoneFactor * offsets.J;

        var a = new double[Size, Size];
        var b = new double[Size];
        void Energy(double weight, double[,] unit, double[] own, int c)
        {
            for (int i = 0; i < Size; i++)
            {
                b[i] += weight * unit[c, i] * own[c];
                for (int j = 0; j < Size; j++) a[i, j] += weight * unit[c, i] * unit[c, j];
            }
        }
        double[] stops = [.. loads.SelectMany(l => new[] { l.From, l.To }).Append(0).Append(begin).Append(finish).Append(length)
            .Select(x => Math.Min(x, length)).Distinct().Order()];
        double root = Math.Sqrt(0.6);
        for (int part = 1; part < stops.Length; part++)
        {
            double middle = (stops[part - 1] + stops[part]) / 2;
            double half = (stops[part] - stops[part - 1]) / 2;
            bool bends = middle > begin && middle < finish;
            foreach (var (place, weight) in new[] { (-root, 5d / 9), (0, 8d / 9), (root, 5d / 9) })
            {
                var (unit, own) = Section(middle + half * place, loads);
                for (int c = 0; c < Size; c++)
                {
                    if (bends || c is 0 or 3) Energy(half * weight * flexibility[c], unit, own, c);
                }
            }
        }
        var conditions = new List<(double[] Row, double Value)>();
        void End(EndFixity end, double distance)
        {
            var springs = end.Components();
            if (springs.All(s => s == null)) return;
            var (unit, own) = Section(distance, loads);
            for (int c = 0; c < Size; c++)
            {
                if (springs[c] is not double spring) continue;
                if (spring > 0) Energy(1 / spring, unit, own, c);
                else conditions.Add(([.. Enumerable.Range(0, Size).Select(i => unit[c, i])], -own[c]));
            }
        }
        End(f.ReleaseI ? new(M2: 0, M3: 0) : settings.Releases.I, offsets.I);
        End(settings.Releases.J, length - offsets.J);
        return Stationary(a, b, conditions);
    }

    // Minimizes rAr/2 + br under the conditions. Each condition is made independent of the earlier ones in the metric of A.
    private double[] Stationary(double[,] a, double[] b, List<(double[] Row, double Value)> conditions)
    {
        var factor = new double[Size, Size];
        for (int i = 0; i < Size; i++)
        for (int j = 0; j <= i; j++)
        {
            double sum = a[i, j];
            for (int k = 0; k < j; k++) sum -= factor[i, k] * factor[j, k];
            if (i != j) factor[i, j] = sum / factor[j, j];
            else factor[i, i] = sum > 0 && double.IsFinite(sum) ? Math.Sqrt(sum) : throw new InvalidDataException($"MS1502 Unrepresentable frame flexibility in {record.Id}.");
        }
        double[] Solve(double[] v)
        {
            var x = (double[])v.Clone();
            for (int i = 0; i < Size; i++)
            {
                for (int k = 0; k < i; k++) x[i] -= factor[i, k] * x[k];
                x[i] /= factor[i, i];
            }
            for (int i = Size - 1; i >= 0; i--)
            {
                for (int k = i + 1; k < Size; k++) x[i] -= factor[k, i] * x[k];
                x[i] /= factor[i, i];
            }
            return x;
        }
        static double Dot(double[] x, double[] y) => x.Zip(y, (p, q) => p * q).Sum();
        double[] r = [.. Solve(b).Select(x => -x)];
        var used = new List<(double[] Row, double Value, double[] Step, double Norm)>();
        foreach (var (given, wanted) in conditions)
        {
            var row = given;
            double value = wanted;
            double whole = Dot(row, Solve(row));
            double scale = Math.Abs(value) + row.Zip(r, (p, q) => Math.Abs(p * q)).Sum();
            foreach (var (other, held, step, norm) in used)
            {
                double share = Dot(row, step) / norm;
                row = [.. row.Zip(other, (p, q) => p - share * q)];
                value -= share * held;
                scale += Math.Abs(share * held);
            }
            var move = Solve(row);
            double size = Dot(row, move);
            if (size <= 1e-12 * whole)
            {
                if (Math.Abs(value) > 1e-9 * Math.Max(scale, 1e-9)) throw new InvalidDataException($"MS1501 The releases of frame {record.Id} cannot carry its loads.");
                continue;
            }
            double change = (value - Dot(row, r)) / size;
            for (int i = 0; i < Size; i++) r[i] += change * move[i];
            used.Add((row, value, move, size));
        }
        return r;
    }
}
