using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Runs the cases that a model defines. A case it cannot run is listed with the reason, never replaced by another one.</summary>
public static class CaseRunner
{
    /// <param name="only">Name of one case, or null for all of them.</param>
    public static AnalysisRun Run(Building model, Definitions definitions, IBuildingSolver solver, string? only = null, CancellationToken token = default)
    {
        var cases = definitions.Cases.IsDefault ? [] : definitions.Cases;
        if (only != null)
        {
            cases = [.. cases.Where(c => c.Name == only)];
            if (cases.IsEmpty) throw new KeyNotFoundException($"Unknown load case {only}.");
        }
        if (cases.IsEmpty) throw new InvalidDataException("MS1603 Define a load case first.");
        var preload = cases.Any(c => c.Stiffness.Source == StiffnessSource.PresetPDelta) ? CaseFactory.PresetPreload(model, definitions) : null;
        var ready = ImmutableArray.CreateBuilder<(string Name, AnalysisRequest Request)>();
        var skipped = ImmutableArray.CreateBuilder<SkippedCase>();
        foreach (var item in cases)
        {
            try
            {
                ready.Add((item.Name, CaseFactory.Create(model, definitions, item, preload).Request()));
            }
            catch (NotSupportedException error) when (only == null)
            {
                skipped.Add(new(item.Name, error.Message));
            }
        }
        if (ready.Count == 0) throw new NotSupportedException("MS1603 No case can run. " + skipped[0].Reason);
        var results = solver.SolveAll(model, [.. ready.Select(r => r.Request)], token);
        return new(model, [.. ready.Zip(results, (r, x) => new CaseResult(r.Name, x, r.Request.Stiffness))],
            only != null || definitions.Combinations.IsDefault ? [] : definitions.Combinations, skipped.ToImmutable());
    }
}
