using Structural.Analysis.Elements;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using Structural.Core.Numerics;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Runs one request: assembles the system, then calls the procedures it asks for. Formulas live in those parts.</summary>
public sealed class BuildingAnalysis(ElementCatalog catalog) : IBuildingSolver
{
    private readonly ElementCatalog catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));

    public BuildingAnalysis() : this(ElementCatalog.Default) { }

    public BuildingAnalysis(ElementRegistry formulations) : this(ElementCatalog.From(formulations ?? throw new ArgumentNullException(nameof(formulations)))) { }

    public BuildingResult Solve(Building building, int modes, CancellationToken token = default, bool storyPDelta = false, bool stability = false) =>
        Solve(building, new AnalysisRequest(modes, storyPDelta ? Tangent.StoryMass : Tangent.Elastic,
            stability ? StabilityCheck.StorySway : StabilityCheck.None), token);

    public BuildingResult Solve(Building building, AnalysisRequest request, CancellationToken token = default) => SolveAll(building, [request], token)[0];

    /// <summary>One assembly and one factor of the elastic stiffness serve every request. Requests that share a preload share its factor too.</summary>
    public ImmutableArray<BuildingResult> SolveAll(Building building, ImmutableArray<AnalysisRequest> requests, CancellationToken token = default)
    {
        foreach (var request in requests) Check(request);
        token.ThrowIfCancellationRequested();
        var system = SystemAssembler.Build(building, catalog, token);
        var elastic = system.Factorize(token);
        var loaded = requests.Where(r => r.Stiffness == Tangent.Preload).Select(r => r.Preload!).Distinct()
            .ToDictionary(p => p, p => PreloadProcedure.Solve(system, elastic, p, token));
        return [.. requests.Select(r => r.Stiffness == Tangent.Preload ? Solve(loaded[r.Preload!].System, loaded[r.Preload!].Factor, r, token) : Solve(system, elastic, r, token))];
    }

    private static void Check(AnalysisRequest request)
    {
        if (!Enum.IsDefined(request.Stiffness) || !Enum.IsDefined(request.Stability) || !double.IsFinite(request.Gravity) || request.Modes < 0 ||
            request.Stiffness == Tangent.Preload && (request.Preload == null || request.Stability != StabilityCheck.None || !(request.Preload.Tolerance > 0)))
        {
            throw new InvalidDataException("MS1603 Invalid analysis request.");
        }
    }

    private static BuildingResult Solve(StructuralSystem system, ILinearFactor elastic, AnalysisRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        bool softened = request.Stiffness == Tangent.StoryMass;
        bool sway = request.Stability == StabilityCheck.StorySway;
        double[] weights = [.. system.Weights.Select(w => w * request.Gravity)];
        var applied = LoadAssembler.Build(system, weights, request, token);
        var drifts = softened || sway ? StoryDrifts.Build(system) : [];
        ILinearFactor factor = softened ? new DriftFactor(elastic, system.Dofs.Size, [.. drifts.Select(d => system.Dofs.Row(d.Dofs, d.Weights, d.Root))], token) : elastic;

        double[] Force(double[] u)
        {
            var force = system.Force(u);
            if (softened) StoryDrifts.AddForce(drifts, u, force);
            system.AddCorrection(u, force);
            return force;
        }
        var solution = StaticProcedure.Solve(system, factor, applied.Nodal, applied.Movement, Force);
        var modes = ModalProcedure.Solve(system, factor, request.Modes, Force, token);
        var actions = FrameForceRecovery.EndForces(system, solution.Displacement, applied, token);
        return new(weights.Sum(), [.. system.Mass], [.. solution.Displacement], [.. solution.Reactions], [.. solution.Base], solution.Residual, modes, actions,
            sway ? SwayStability.Solve(system.Dofs, drifts, elastic, token) : null)
        {
            Inertia = [.. system.Inertia],
            Store = new(FrameForceRecovery.Stations(system, actions, applied, solution.Displacement, token), ShellForceRecovery.Forces(system, solution.Displacement, token))
        };
    }
}
