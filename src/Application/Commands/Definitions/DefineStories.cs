using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Replaces the story table. Points keep their offset from the story they belong to.</summary>
public sealed record DefineStories(ImmutableArray<StoryDefinition> Stories) : DefinitionCommand
{
    public override string Name => nameof(DefineStories);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (Stories.IsDefaultOrEmpty || Stories.Any(s => s == null) || Stories.Select(s => s.Id).Distinct().Count() != Stories.Length)
        {
            throw new InvalidDataException("Supply stories with unique names.");
        }
        var before = d.Definitions.Stories.ToDictionary(s => s.Id, s => s.Elevation);
        var after = Stories.ToDictionary(s => s.Id, s => s.Elevation);
        var points = d.Points.Select(p => after.TryGetValue(p.Story, out double z) && z != before[p.Story]
            ? p with { Position = p.Position with { Z = z + (p.Position.Z - before[p.Story]) } } : p);
        return d with { Points = [.. points], Definitions = d.Definitions with { Stories = Stories } };
    }
}
