using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Replaces the story table. Points keep their offset from the story they belong to. Names, when given, follow the order of the stories.</summary>
public sealed record DefineStories(ImmutableArray<StoryDefinition> Stories, ImmutableArray<string> Names = default) : DefinitionCommand
{
    public override string Name => nameof(DefineStories);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (Stories.IsDefaultOrEmpty || Stories.Any(s => s == null) || Stories.Select(s => s.Id).Distinct().Count() != Stories.Length)
        {
            throw new InvalidDataException("Supply stories with unique keys.");
        }
        if (!Names.IsDefault && Names.Length != Stories.Length) throw new InvalidDataException("Supply one name for each story.");
        var before = d.Definitions.Stories.ToDictionary(s => s.Id, s => s.Elevation);
        var after = Stories.ToDictionary(s => s.Id, s => s.Elevation);
        var points = d.Points.Select(p => after.TryGetValue(p.Story, out double z) && z != before[p.Story]
            ? p with { Position = p.Position with { Z = z + (p.Position.Z - before[p.Story]) } } : p);
        var names = before.Keys.Where(id => !after.ContainsKey(id)).Aggregate(d.Definitions.Names, (kept, id) => Without(kept, DefinitionKind.Story, id.Value));
        if (!Names.IsDefault)
        {
            names = Stories.Aggregate(names, (kept, s) => Without(kept, DefinitionKind.Story, s.Id.Value));
            DefinitionName[] changed = [.. Stories.Zip(Names).Where(x => x.First.Id.Value != x.Second).Select(x => new DefinitionName(DefinitionKind.Story, x.First.Id.Value, x.Second))];
            if (changed.Length > 0) names = [.. names.IsDefault ? [] : names, .. changed];
        }
        return d with { Points = [.. points], Definitions = d.Definitions with { Stories = Stories, Names = names } };
    }
}
