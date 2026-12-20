using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Response of one case of a run. A modal case has modes and no forces.</summary>
public sealed record CaseResult(string Name, BuildingResult Result, Tangent Stiffness)
{
    public bool IsStatic => Result.Modes.IsEmpty;

    public Study Study(Building model) => new(model, Result, Stiffness == Tangent.StoryMass) { LoadPDelta = Stiffness == Tangent.Preload };
}
