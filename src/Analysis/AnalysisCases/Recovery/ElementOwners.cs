using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

/// <summary>The physical object behind each frame and shell element, or null.</summary>
internal static class ElementOwners
{
    public static (PhysicalObject?[] Frames, PhysicalObject?[] Shells) Of(Building model)
    {
        var lines = new PhysicalObject?[model.Frames.Length];
        var surfaces = new PhysicalObject?[model.Panels.Length + model.Quads.Length];
        var members = model.Input?.Objects ?? model.Members;
        foreach (var member in members.IsDefault ? [] : members)
        {
            var owners = member.Joints.Length == 2 ? lines : surfaces;
            foreach (int index in member.ElementIndices) owners[index] = member;
        }
        return (lines, surfaces);
    }
}
