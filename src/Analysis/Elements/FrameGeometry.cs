using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Geometric stiffness of a frame with rigid ends, and the line between the ends of its flexible part.</summary>
internal sealed class FrameGeometry
{
    private const int Size = 12;
    private readonly FrameAssignments settings;
    private readonly FrameFactors factors;
    private readonly double[,] ends;
    private readonly V3[] axes;
    private readonly double clear;

    public FrameGeometry(Frame record, V3 span)
    {
        settings = record.Assignments ?? new();
        factors = record.Factors ?? new();
        axes = Elements.Axes(span, factors.Angle);
        ends = AssignedFrame.EndMotion(record, axes);
        clear = span.Length() - settings.Offsets.I - settings.Offsets.J;
    }

    /// <summary>The work of the axial force on the slopes of the axis, as a 12 by 12 matrix.</summary>
    public double[,] Matrix(double tension)
    {
        var k = new double[Size, Size];
        Plane(1, 5, 1, settings.Releases.I.V2, settings.Releases.J.V2, settings.Releases.I.M3, settings.Releases.J.M3);
        Plane(2, 4, -1, settings.Releases.I.V3, settings.Releases.J.V3, settings.Releases.I.M2, settings.Releases.J.M2);
        return k;

        void Plane(int shift, int turn, int sign, params double?[] springs)
        {
            var chord = Row(d => (ends[6 + shift, d] - ends[shift, d]) / clear);
            Add(tension * clear, chord, chord);
            // A rigid end turns with its joint.
            Add(tension * settings.Offsets.I, Row(d => ends[turn, d]), Row(d => ends[turn, d]));
            Add(tension * settings.Offsets.J, Row(d => ends[6 + turn, d]), Row(d => ends[6 + turn, d]));
            // A released or sprung end does not follow its joint, so the member keeps the effect of its chord only.
            if (factors.ReleaseI || springs.Any(s => s != null)) return;
            var left = Row(d => sign * ends[turn, d] - chord[d]);
            var right = Row(d => sign * ends[6 + turn, d] - chord[d]);
            Add(tension * clear * 2 / 15, left, left);
            Add(tension * clear * 2 / 15, right, right);
            Add(-tension * clear / 15, left, right);
        }

        void Add(double factor, double[] a, double[] b)
        {
            for (int i = 0; i < Size; i++)
            for (int j = 0; j < Size; j++) k[i, j] += factor * (a[i] * b[j] + a[j] * b[i]) / 2;
        }
    }

    public V3 Offset(double distance, double[] motion)
    {
        double At(double[] row) => row.Select((v, i) => v * motion[i]).Sum();
        double along = Math.Clamp((distance - settings.Offsets.I) / clear, 0, 1);
        double Across(int axis)
        {
            double start = 0;
            for (int d = 0; d < 3; d++) start += axes[axis][d] * motion[d];
            return At(Row(d => (1 - along) * ends[axis, d] + along * ends[6 + axis, d])) - start;
        }
        return new(0, Across(1), Across(2));
    }

    private static double[] Row(Func<int, double> value) => [.. Enumerable.Range(0, Size).Select(value)];
}
