using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Analysis.AnalysisCases;

public enum Tangent { Elastic, StoryMass }
public enum StabilityCheck { None, StorySway }
public readonly record struct JointLoad(int Node, double Fx = 0, double Fy = 0, double Fz = 0,
    double Mx = 0, double My = 0, double Mz = 0);

public sealed record AnalysisRequest(int Modes = 0, Tangent Stiffness = Tangent.Elastic,
    StabilityCheck Stability = StabilityCheck.None, double Gravity = 1, ImmutableArray<JointLoad> Loads = default);

public interface IBuildingSolver
{
    BuildingResult Solve(Building building, AnalysisRequest request, CancellationToken token = default);
}

public sealed record CaseOutput(BuildingResult Response, DirectionPeak[]? Peaks = null)
{
    public ResultStore Results => Response.Store;
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "Type")]
[JsonDerivedType(typeof(LinearStaticCase), "LinearStatic")]
[JsonDerivedType(typeof(ModalCase), "Modal")]
[JsonDerivedType(typeof(PDeltaCase), "PDelta")]
[JsonDerivedType(typeof(ResponseSpectrumCase), "ResponseSpectrum")]
public interface IAnalysisCase
{
    string Name { get; }
    AnalysisRequest Request();
    CaseOutput Execute(IBuildingSolver solver, Building building, CancellationToken token) =>
        new(solver.Solve(building, Request(), token));
}

public sealed record LinearStaticCase(string Name, double Gravity = 1,
    ImmutableArray<JointLoad> Loads = default) : IAnalysisCase
{
    public AnalysisRequest Request() => new(Gravity: Gravity, Loads: Loads);
}

public sealed record ModalCase(string Name, int Modes, StabilityCheck Stability = StabilityCheck.None) : IAnalysisCase
{
    public AnalysisRequest Request() => Modes > 0 ? new(Modes, Stability: Stability) :
        throw new InvalidDataException("MS1603 A modal case needs a positive mode count.");
}

public sealed record PDeltaCase(string Name, int Modes = 0, StabilityCheck Stability = StabilityCheck.None,
    ImmutableArray<JointLoad> Loads = default) : IAnalysisCase
{
    public AnalysisRequest Request() => new(Modes, Tangent.StoryMass, Stability, Loads: Loads);
}

public sealed record ResponseSpectrumCase(string Name, int Modes, Spectrum Function,
    Tangent Stiffness = Tangent.Elastic, StabilityCheck Stability = StabilityCheck.None) : IAnalysisCase
{
    public AnalysisRequest Request() => Modes > 0 && Function != null ? new(Modes, Stiffness, Stability) :
        throw new InvalidDataException("MS1603 A spectrum case needs modes and a spectrum.");

    public CaseOutput Execute(IBuildingSolver solver, Building building, CancellationToken token)
    {
        var response = solver.Solve(building, Request(), token);
        return new(response, ResponseSpectrum.Analyze(response, Function, token));
    }
}

public static class CaseFactory
{
    public static IAnalysisCase Study(int modes, Tangent tangent, StabilityCheck check = StabilityCheck.None) =>
        tangent switch
        {
            Tangent.StoryMass => new PDeltaCase("PDelta", modes, check),
            Tangent.Elastic when modes == 0 && check == StabilityCheck.None => new LinearStaticCase("Gravity"),
            Tangent.Elastic when modes == 0 => new SwayCase(check),
            Tangent.Elastic => new ModalCase("Modal", modes, check),
            _ => throw new InvalidDataException("MS1603 Unknown stiffness.")
        };

    private sealed record SwayCase(StabilityCheck Check) : IAnalysisCase
    {
        public string Name => "Sway";
        public AnalysisRequest Request() => new(Stability: Check);
    }
}
