using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Results of the cases of one model. Combinations are worked out from them when they are read.</summary>
public sealed record AnalysisRun(Building Model, ImmutableArray<CaseResult> Cases, ImmutableArray<CombinationDefinition> Combinations, ImmutableArray<SkippedCase> Skipped)
{
    /// <summary>The cases, then the combinations that have every result they need.</summary>
    public ImmutableArray<ResultSource> Sources => [.. Cases.Select(c => new ResultSource(c.Name)),
        .. Combinations.Where(c => Missing(c.Name) == null).Select(c => new ResultSource(c.Name, true))];

    /// <summary>Combines any list of values that depends linearly on the response of a case.</summary>
    public ValueRange Read(ResultSource source, Func<BuildingResult, ImmutableArray<double>> read, CancellationToken token = default)
    {
        if (source.IsCombination && Missing(source.Name) is { } missing) throw new NotSupportedException($"MS1603 Combination {source.Name} needs {missing}.");
        // A case used by several nested combinations is read once.
        var known = new Dictionary<ResultSource, ValueRange>();
        return Value(source);

        ValueRange Value(ResultSource at)
        {
            token.ThrowIfCancellationRequested();
            if (known.TryGetValue(at, out var found)) return found;
            if (at.IsCombination)
            {
                var combination = Combination(at.Name);
                found = CombinationMath.Combine(combination.Kind, [.. combination.Terms.Select(t => (Value(new(t.Name, t.Nested)), t.Factor))], token);
            }
            else
            {
                var values = read(Case(at.Name).Result);
                found = new(values, values);
            }
            known.Add(at, found);
            return found;
        }
    }

    /// <summary>Displacements, reactions and forces of a case or combination.</summary>
    public Bounds Respond(ResultSource source, CancellationToken token = default)
    {
        if (Cases.IsEmpty) throw new InvalidDataException("MS1603 The run has no case.");
        return ResponseReader.Combine(Cases[0].Result, read => Read(source, read, token));
    }

    /// <summary>The response as one state, for drawing. A combination with two ends has no single shape.</summary>
    public Study Shape(ResultSource source, CancellationToken token = default)
    {
        if (!source.IsCombination)
        {
            var item = Case(source.Name);
            return new(Model, item.Result, item.Stiffness == Tangent.StoryMass);
        }
        var bounds = Respond(source, token);
        if (!ReferenceEquals(bounds.Lower, bounds.Upper)) throw new NotSupportedException($"MS1603 Combination {source.Name} has largest and smallest values, not one shape.");
        var state = bounds.Lower;
        // A combination is not solved, so it has no residual.
        return new(Model, new(Read(source, r => [r.WeightN], token).Lower[0], Cases[0].Result.MassKg, state.U, state.Reactions, state.Base, double.NaN, [], []) { Store = state.Results }, false);
    }

    /// <summary>The first case a combination needs and the run does not have, or null.</summary>
    private string? Missing(string combination) => Combination(combination).Terms.Select(t =>
        t.Nested ? Missing(t.Name) : Cases.FirstOrDefault(c => c.Name == t.Name) is not { } found ? $"case {t.Name}, which did not run"
            : found.IsStatic ? null : $"forces of modal case {t.Name}, which has none").FirstOrDefault(m => m != null);

    private CaseResult Case(string name) => Cases.FirstOrDefault(c => c.Name == name) ?? throw new KeyNotFoundException($"Unknown load case {name}.");

    private CombinationDefinition Combination(string name) =>
        Combinations.FirstOrDefault(c => c.Name == name) ?? throw new KeyNotFoundException($"Unknown combination {name}.");
}
