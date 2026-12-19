using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public static class CaseFactory
{
    /// <summary>The gravity pattern of a model, its weight and its joint forces, with modes or story P-Delta on request.</summary>
    public static IAnalysisCase Study(Building model, int modes, Tangent tangent, StabilityCheck check = StabilityCheck.None)
    {
        var loads = model.Patterns.IsDefaultOrEmpty ? [] : model.Patterns[0].Joints;
        if ((tangent == Tangent.StoryMass || check != StabilityCheck.None) && loads.Any(l => l.Fz != 0))
        {
            throw new InvalidDataException("MS1603 Story P-Delta and sway checks take the story weight from mass, so vertical joint forces are not supported with them.");
        }
        return tangent switch
        {
            Tangent.StoryMass => new PDeltaCase("PDelta", modes, check, loads),
            Tangent.Elastic when modes == 0 && check == StabilityCheck.None => new LinearStaticCase("Gravity", Loads: loads),
            Tangent.Elastic when modes == 0 => new SwayCase(check, loads),
            Tangent.Elastic => new ModalCase("Modal", modes, check, loads),
            _ => throw new InvalidDataException("MS1603 Unknown stiffness.")
        };
    }

    /// <summary>Turns a linear static case of the model into a request. Self-weight and joint forces of its patterns are added up.</summary>
    public static IAnalysisCase Static(Building model, LoadCaseDefinition definition)
    {
        if (definition.Options is not LinearStaticOptions || definition.Stiffness.Source != StiffnessSource.Unstressed ||
            definition.Loads.Any(l => l is not PatternCaseLoad))
        {
            throw new NotSupportedException($"MS1603 Case {definition.Name} cannot run yet. Linear static cases with load patterns can.");
        }
        var patterns = (model.Patterns.IsDefault ? [] : model.Patterns).ToDictionary(p => p.Pattern);
        double weight = 0;
        var loads = new SortedDictionary<int, double[]>();
        foreach (var term in definition.Loads.Cast<PatternCaseLoad>())
        {
            if (!patterns.TryGetValue(term.Pattern, out var pattern)) throw new InvalidDataException($"MS1603 The model has no loads for pattern {term.Pattern.Value}.");
            weight += term.Factor * pattern.SelfWeight;
            foreach (var l in pattern.Joints)
            {
                if (!loads.TryGetValue(l.Node, out var sum)) loads.Add(l.Node, sum = new double[6]);
                double[] values = [l.Fx, l.Fy, l.Fz, l.Mx, l.My, l.Mz];
                for (int i = 0; i < 6; i++) sum[i] += term.Factor * values[i];
            }
        }
        // The weights of the model already carry the multiplier of the gravity pattern.
        double own = model.Patterns.IsDefaultOrEmpty ? 1 : model.Patterns[0].SelfWeight;
        if (own == 0 && weight != 0) throw new NotSupportedException("MS1603 Give the gravity pattern a self-weight multiplier to use self-weight in other patterns.");
        return new LinearStaticCase(definition.Name, weight == 0 ? 0 : weight / own,
            [.. loads.Select(x => new JointLoad(x.Key, x.Value[0], x.Value[1], x.Value[2], x.Value[3], x.Value[4], x.Value[5]))]);
    }

    private sealed record SwayCase(StabilityCheck Check, ImmutableArray<JointLoad> Loads) : IAnalysisCase
    {
        public string Name => "Sway";
        public AnalysisRequest Request() => new(Stability: Check, Loads: Loads);
    }
}
