using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Combines ranges of values. A negative factor swaps the two ends of a term.</summary>
internal static class CombinationMath
{
    public static ValueRange Combine(CombinationKind kind, IReadOnlyList<(ValueRange Range, double Factor)> terms, CancellationToken token)
    {
        int count = terms[0].Range.Lower.Length;
        if (terms.Any(t => t.Range.Lower.Length != count || t.Range.Upper.Length != count)) throw new InvalidDataException("MS1603 Combined results have different lengths.");
        bool single = kind == CombinationKind.LinearAdd && terms.All(t => t.Range.IsSingle);
        var lower = new double[count];
        var upper = single ? lower : new double[count];
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            lower[i] = Reduce(kind, terms, i, false);
            if (!single) upper[i] = Reduce(kind, terms, i, true);
        }
        var first = ImmutableArray.Create(lower);
        return new(first, single ? first : ImmutableArray.Create(upper));
    }

    private static double Reduce(CombinationKind kind, IReadOnlyList<(ValueRange Range, double Factor)> terms, int index, bool top)
    {
        double sum = 0;
        double extreme = top ? double.NegativeInfinity : double.PositiveInfinity;
        foreach (var (range, factor) in terms)
        {
            double a = factor * range.Lower[index];
            double b = factor * range.Upper[index];
            if (!double.IsFinite(a) || !double.IsFinite(b)) throw new ArithmeticException("Nonfinite case contribution.");
            double value = top ? Math.Max(a, b) : Math.Min(a, b);
            double size = Math.Max(Math.Abs(a), Math.Abs(b));
            extreme = top ? Math.Max(extreme, value) : Math.Min(extreme, value);
            sum += kind switch
            {
                CombinationKind.LinearAdd => value,
                CombinationKind.Range => top ? Math.Max(0, value) : Math.Min(0, value),
                CombinationKind.AbsoluteAdd => size,
                CombinationKind.SRSS => size * size,
                _ => 0
            };
        }
        if (!double.IsFinite(sum)) throw new ArithmeticException("Nonfinite combination.");
        return kind switch
        {
            CombinationKind.Envelope => extreme,
            CombinationKind.AbsoluteAdd => top ? sum : -sum,
            CombinationKind.SRSS => top ? Math.Sqrt(sum) : -Math.Sqrt(sum),
            _ => sum
        };
    }
}
