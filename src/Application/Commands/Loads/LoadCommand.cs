using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Edits one kind of load on the chosen objects. Other objects, patterns and kinds keep their loads.</summary>
public abstract record LoadCommand(ImmutableArray<ObjectId> Members, LoadEditMode Mode) : GeometryCommand
{
    public override ObjectId Target => Members.IsDefaultOrEmpty ? default : Members[0];

    /// <summary>The new loads of all members. Not used when deleting.</summary>
    private protected abstract IEnumerable<IObjectLoad> Build(GeometryEdit edit);

    /// <summary>True when the existing load has the pattern and kind of this command.</summary>
    protected abstract bool Matches(IObjectLoad load);

    private protected sealed override void Edit(GeometryEdit edit)
    {
        if (Members.IsDefaultOrEmpty || Members.Distinct().Count() != Members.Length) throw new InvalidDataException("Choose distinct objects.");
        if (!Enum.IsDefined(Mode)) throw new InvalidDataException("Choose add, replace or delete.");
        var chosen = Members.ToHashSet();
        var loads = edit.Loads;
        if (Mode != LoadEditMode.Add)
        {
            int before = loads.ObjectLoads().Count();
            loads = loads.Rewrite(l => chosen.Contains(l.Target) && Matches(l) ? [] : [l]);
            if (Mode == LoadEditMode.Delete && loads.ObjectLoads().Count() == before) throw new InvalidDataException("No matching load to delete.");
        }
        if (Mode != LoadEditMode.Delete)
        {
            var added = Build(edit).ToArray();
            bool first = true;
            loads = loads.ObjectLoads().Any() ? loads.Rewrite(l =>
            {
                if (!first) return [l];
                first = false;
                return [l, .. added];
            }) : LoadSet(loads, added);
        }
        edit.Loads = loads;
    }

    private static LoadAssignments LoadSet(LoadAssignments loads, IObjectLoad[] added) => loads with
    {
        PointForces = [.. added.OfType<PointForce>()],
        PointDisplacements = [.. added.OfType<PointDisplacement>()],
        FrameConcentrated = [.. added.OfType<FrameConcentratedLoad>()],
        FrameDistributed = [.. added.OfType<FrameDistributedLoad>()],
        AreaUniform = [.. added.OfType<AreaUniformLoad>()],
        AreaLoadSets = [.. added.OfType<AreaLoadSet>()]
    };
}
