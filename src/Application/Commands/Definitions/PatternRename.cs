using Structural.Core.Domain;

namespace Structural.Application.Commands;

internal static class PatternRename
{
    public static PhysicalModel Apply(PhysicalModel d, LoadPatternId from, LoadPatternId to)
    {
        LoadPatternId Swap(LoadPatternId id) => id == from ? to : id;
        var s = d.Definitions;
        var loads = d.Loads?.Rewrite(load => [load switch
        {
            PointForce x => x with { Pattern = Swap(x.Pattern) },
            PointDisplacement x => x with { Pattern = Swap(x.Pattern) },
            FrameConcentratedLoad x => x with { Pattern = Swap(x.Pattern) },
            FrameDistributedLoad x => x with { Pattern = Swap(x.Pattern) },
            AreaUniformLoad x => x with { Pattern = Swap(x.Pattern) },
            _ => load
        }]);
        return d with
        {
            GravityPattern = Swap(d.GravityPattern),
            Loads = loads == null ? null : loads with { Diaphragm = [.. loads.Diaphragm.Select(x => x with { Pattern = Swap(x.Pattern) })] },
            Definitions = s with
            {
                MassSource = s.MassSource.Loads.IsDefault ? s.MassSource
                    : s.MassSource with { Loads = [.. s.MassSource.Loads.Select(x => x with { Pattern = Swap(x.Pattern) })] },
                LoadSets = s.LoadSets.IsDefault ? s.LoadSets
                    : [.. s.LoadSets.Select(x => x with { Rows = [.. x.Rows.Select(r => r with { Pattern = Swap(r.Pattern) })] })],
                Cases = s.Cases.IsDefault ? s.Cases : [.. s.Cases.Select(c => c with
                {
                    Loads = [.. c.Loads.Select(l => l is PatternCaseLoad p ? p with { Pattern = Swap(p.Pattern) } : l)]
                })],
                PDelta = s.PDelta == null ? null : s.PDelta with { Loads = [.. s.PDelta.Loads.Select(x => x with { Pattern = Swap(x.Pattern) })] }
            }
        };
    }
}
