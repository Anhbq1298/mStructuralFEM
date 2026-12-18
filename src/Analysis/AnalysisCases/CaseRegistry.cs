using System.Collections.Immutable;
using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

public enum CombinationMethod { LinearAdd, Envelope, AbsAdd, SRSS, Range }
public sealed record CaseTerm(string Case, double Factor);
public sealed record LoadCombination(string Name, CombinationMethod Method, ImmutableArray<CaseTerm> Terms);
public sealed record CaseBatch(ImmutableArray<IAnalysisCase> Cases, ImmutableArray<LoadCombination> Combinations);
public sealed record CombinedResponse(double[] U, double[] Reactions, double[] Base, ResultStore Results);
public sealed record Bounds(CombinedResponse Lower, CombinedResponse Upper);
public sealed record BatchOutput(ImmutableDictionary<string, CaseOutput> Cases, ImmutableDictionary<string, Bounds> Combinations)
{
    public string Status => "Preview";
}

public sealed class CaseRegistry(IBuildingSolver solver)
{
    public BatchOutput Run(Building model, CaseBatch batch, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (batch.Cases.IsDefaultOrEmpty || batch.Combinations.IsDefault)
        {
            throw new InvalidDataException("MS1603 Supply cases and a combinations list.");
        }
        var names = new Dictionary<string, IAnalysisCase>(StringComparer.Ordinal);
        foreach (var item in batch.Cases)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Name) || !names.TryAdd(item.Name, item))
            {
                throw new InvalidDataException("MS1603 Missing or duplicate case name.");
            }
        }
        var seen = new HashSet<string>(names.Keys);
        foreach (var combo in batch.Combinations)
        {
            if (combo == null || string.IsNullOrWhiteSpace(combo.Name) || !seen.Add(combo.Name) ||
                !Enum.IsDefined(combo.Method) || combo.Terms.IsDefaultOrEmpty ||
                combo.Terms.Any(t => t == null || !double.IsFinite(t.Factor) || string.IsNullOrWhiteSpace(t.Case) ||
                    !names.TryGetValue(t.Case, out var item) || item is not (LinearStaticCase or PDeltaCase)) ||
                combo.Terms.Select(t => t.Case).Distinct().Count() != combo.Terms.Length)
            {
                throw new InvalidDataException("MS1603 Require unique combination names and distinct signed static or PDelta terms.");
            }
        }
        var results = ImmutableDictionary.CreateBuilder<string, CaseOutput>();
        foreach (var item in batch.Cases)
        {
            token.ThrowIfCancellationRequested();
            results.Add(item.Name, item.Execute(solver, model, token));
        }
        var combinations = ImmutableDictionary.CreateBuilder<string, Bounds>();
        foreach (var combo in batch.Combinations)
        {
            var sources = combo.Terms.Select(t => (results[t.Case].Response, t.Factor)).ToArray();
            var lower = Combine(sources, combo.Method, false, token);
            var upper = combo.Method == CombinationMethod.LinearAdd ? lower : Combine(sources, combo.Method, true, token);
            combinations.Add(combo.Name, new(lower, upper));
        }
        return new(results.ToImmutable(), combinations.ToImmutable());
    }

    private static CombinedResponse Combine((BuildingResult Result, double Factor)[] terms,
        CombinationMethod method, bool upper, CancellationToken token)
    {
        var first = terms[0].Result;
        double Reduce(Func<BuildingResult, double> read)
        {
            token.ThrowIfCancellationRequested();
            double sum = 0;
            double extreme = upper ? double.NegativeInfinity : double.PositiveInfinity;
            foreach (var (result, factor) in terms)
            {
                double value = factor * read(result);
                if (!double.IsFinite(value)) throw new ArithmeticException("Nonfinite case contribution.");
                extreme = upper ? Math.Max(extreme, value) : Math.Min(extreme, value);
                sum += method switch
                {
                    CombinationMethod.LinearAdd => value,
                    CombinationMethod.Range => upper ? Math.Max(0, value) : Math.Min(0, value),
                    CombinationMethod.AbsAdd => Math.Abs(value),
                    CombinationMethod.SRSS => value * value,
                    _ => 0
                };
            }
            if (!double.IsFinite(sum)) throw new ArithmeticException("Nonfinite combination.");
            return method switch
            {
                CombinationMethod.Envelope => extreme,
                CombinationMethod.AbsAdd => upper ? sum : -sum,
                CombinationMethod.SRSS => upper ? Math.Sqrt(sum) : -Math.Sqrt(sum),
                _ => sum
            };
        }
        double[] Vector(Func<BuildingResult, double[]> read) =>
            Enumerable.Range(0, read(first).Length).Select(i => Reduce(r => read(r)[i])).ToArray();
        var frames = first.Store.Frames.Select((row, i) => row with
        {
            P = Reduce(r => r.Store.Frames[i].P),
            V2 = Reduce(r => r.Store.Frames[i].V2),
            V3 = Reduce(r => r.Store.Frames[i].V3),
            T = Reduce(r => r.Store.Frames[i].T),
            M2 = Reduce(r => r.Store.Frames[i].M2),
            M3 = Reduce(r => r.Store.Frames[i].M3)
        });
        var shells = first.Store.Shells.Select((row, i) => row with
        {
            F11 = Reduce(r => r.Store.Shells[i].F11),
            F22 = Reduce(r => r.Store.Shells[i].F22),
            F12 = Reduce(r => r.Store.Shells[i].F12),
            M11 = Reduce(r => r.Store.Shells[i].M11),
            M22 = Reduce(r => r.Store.Shells[i].M22),
            M12 = Reduce(r => r.Store.Shells[i].M12),
            V13 = Reduce(r => r.Store.Shells[i].V13),
            V23 = Reduce(r => r.Store.Shells[i].V23)
        });
        return new(Vector(r => r.U), Vector(r => r.Reactions), Vector(r => r.Base), new([.. frames], [.. shells]));
    }
}
