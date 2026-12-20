using Structural.Analysis.Results;
using System.Collections.Immutable;
namespace Structural.Analysis.AnalysisCases;

public static class ResponseSpectrum
{
    public static ImmutableArray<DirectionPeak> Analyze(BuildingResult result, Spectrum input, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (input.Periods is not { Length: >= 2 } t || input.Acceleration is not { } a || a.Length != t.Length ||
        !a.All(v => double.IsFinite(v) && v >= 0) || !t.All(v => double.IsFinite(v) && v >= 0) || t.Zip(t.Skip(1), (x, y) => y <= x).Any(v => v) ||
        !(input.Damping > 0 && input.Damping < 1 && input.Scale > 0 && input.MinimumBaseShearN >= 0 && double.IsFinite(input.Scale + input.MinimumBaseShearN)) ||
        input.Combination is not ("SRSS" or "CQC") || result.Modes.Length == 0)
            throw new InvalidDataException("Invalid spectrum, damping, scale, combination or modal basis.");
        double Sa(double period)
        {
            if (period < t[0] || period > t[^1]) throw new InvalidDataException("Spectrum must span all modal periods.");
            int i = Array.FindIndex(t, 1, v => v >= period);
            return a[i - 1] + (a[i] - a[i - 1]) * ((period - t[i - 1]) / (t[i] - t[i - 1]));
        }
        var modes = result.Modes; int n = modes.Length;
        var correlation = new double[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
        {
            if (i == j) { correlation[i, j] = 1; continue; }
            if (input.Combination == "SRSS") continue;
            double ratio = modes[i].Period / modes[j].Period, z2 = input.Damping * input.Damping;
            correlation[i, j] = 8 * z2 * (1 + ratio) * Math.Pow(ratio, 1.5) / (Math.Pow(1 - ratio * ratio, 2) + 4 * z2 * ratio * Math.Pow(1 + ratio, 2));
        }
        double Cov(double[] x, double[] y)
        {
            double v = 0; for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) v += correlation[i, j] * x[i] * y[j];
            if (!double.IsFinite(v)) throw new ArithmeticException("Nonfinite modal combination.");
            return v;
        }
        // Results made without a solver hold the lateral mass only.
        double Mass(int node, int axis) => result.Inertia.IsDefaultOrEmpty ? result.MassKg[node] : result.Inertia[6 * node + axis];
        DirectionPeak Peak(int axis)
        {
            var actions = new double[n]; var factors = new double[n];
            for (int i = 0; i < n; i++)
            {
                var mode = modes[i]; double gamma = Enumerable.Range(0, result.MassKg.Length).Sum(j => Mass(j, axis) * mode.Shape[6 * j + axis]);
                double acceleration = Sa(mode.Period) * input.Scale;
                actions[i] = gamma * gamma * acceleration;
                factors[i] = gamma * acceleration * Math.Pow(mode.Period / (2 * Math.PI), 2);
            }
            double shear = Math.Sqrt(Cov(actions, actions));
            if (shear == 0 && input.MinimumBaseShearN > 0) throw new InvalidDataException("Cannot scale zero base shear.");
            double multiplier = shear == 0 ? 1 : Math.Max(1, input.MinimumBaseShearN / shear);
            var peaks = new double[result.U.Length]; var signed = new double[peaks.Length];
            for (int d = 0; d < peaks.Length; d++)
            {
                token.ThrowIfCancellationRequested();
                var values = modes.Select((m, i) => m.Shape[d] * factors[i]).ToArray();
                peaks[d] = Math.Sqrt(Cov(values, values)) * multiplier;
                signed[d] = shear == 0 ? 0 : Cov(values, actions) / shear * multiplier;
                if (!double.IsFinite(peaks[d] + signed[d])) throw new ArithmeticException("Invalid combined response.");
            }
            return new(axis == 0 ? "RX" : "RY", modes.Sum(m => m.Participation[axis]), shear * multiplier, input.Scale * multiplier, [.. peaks], [.. signed]);
        }
        return [Peak(0), Peak(1)];
    }
}
