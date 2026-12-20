using System.Collections.Immutable;
using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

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
            var layout = results[combo.Terms[0].Case].Response;
            combinations.Add(combo.Name, ResponseReader.Combine(layout, read => CombinationMath.Combine(Kind(combo.Method),
                [.. combo.Terms.Select(t => (Single(read(results[t.Case].Response)), t.Factor))], token)));
        }
        return new(results.ToImmutable(), combinations.ToImmutable());
    }

    private static ValueRange Single(ImmutableArray<double> values) => new(values, values);

    private static CombinationKind Kind(CombinationMethod method) => method switch
    {
        CombinationMethod.LinearAdd => CombinationKind.LinearAdd,
        CombinationMethod.Envelope => CombinationKind.Envelope,
        CombinationMethod.AbsAdd => CombinationKind.AbsoluteAdd,
        CombinationMethod.SRSS => CombinationKind.SRSS,
        CombinationMethod.Range => CombinationKind.Range,
        _ => throw new InvalidDataException("MS1603 Unknown combination method.")
    };
}
