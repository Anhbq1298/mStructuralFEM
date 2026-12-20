using Structural.Analysis.Elements;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

internal static class ShellForceRecovery
{
    public static ImmutableArray<ShellResult> Forces(StructuralSystem system, double[] displacement, CancellationToken token)
    {
        var owners = ElementOwners.Of(system.Building).Shells;
        var results = ImmutableArray.CreateBuilder<ShellResult>();
        foreach (var part in system.Parts)
        {
            if (part.Element is not IShellResultElement shell) continue;
            token.ThrowIfCancellationRequested();
            var owner = results.Count < owners.Length ? owners[results.Count] : null;
            var f = shell.Forces(displacement).Turn(owner?.AxisDegrees ?? 0);
            results.Add(new(new(MemberFamily.Shell, owner?.Label ?? part.Element.Id, owner?.Story ?? system.Building.Nodes[part.Element.Nodes[0]].Story),
                part.Element.Id, f.F11, f.F22, f.F12, f.M11, f.M22, f.M12, f.V13, f.V23)
            {
                Object = owner?.Id
            });
        }
        return results.ToImmutable();
    }
}
