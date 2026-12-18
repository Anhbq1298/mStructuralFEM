using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

public static class BlankModel
{
    public static PhysicalModel Create(int levels = 3, double heightM = 3)
    {
        if (levels is < 1 or > 200 || !double.IsFinite(heightM * levels) || heightM <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(levels), "Use 1 to 200 stories and a positive height in metres.");
        }
        var stories = Enumerable.Range(0, levels + 1).Select(i =>
            new StoryDefinition(new(i == 0 ? "Base" : $"L{i:00}"), i * heightM, i == 0 ? 0 : heightM));
        var concrete = new Material(new("Concrete"), MaterialKind.Concrete, 30e9, 0.2, 24000, 24000 / 9.80665);
        var dead = new LoadPattern(new("DEAD"), LoadPatternType.Dead, 1);
        var definitions = new Definitions([concrete],
            [new RectangleSection(new("B300x500"), concrete.Id, 0.3, 0.5),
             new RectangleSection(new("C400x400"), concrete.Id, 0.4, 0.4)],
            [new SlabSection(new("Slab 150"), concrete.Id, 0.15),
             new WallSection(new("Wall 200"), concrete.Id, 0.2)],
            stories.ToImmutableArray(), [dead], new("Self mass"));
        return new(DocVersion.New(), definitions, dead.Id, [], [], []);
    }
}
