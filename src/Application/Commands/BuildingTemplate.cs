using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Builds a regular frame on a grid with fixed column bases.</summary>
public static class BuildingTemplate
{
    public static PhysicalModel Create(ImmutableArray<double> bayX, ImmutableArray<double> bayY, int levels, double heightM,
        bool slabs = true, CancellationToken token = default)
    {
        var model = GridTemplate.Create(bayX, bayY, levels, heightM);
        var d = model.Definitions;
        string grid = d.Grids[0].Name;
        foreach (var story in d.Stories.OrderBy(s => s.Elevation).Skip(1))
        {
            model = new DrawOnGrid(grid, story.Id, GridDrawing.Columns, "C400x400").Apply(model, token);
            model = new DrawOnGrid(grid, story.Id, GridDrawing.Beams, "B300x500").Apply(model, token);
            if (slabs) model = new DrawOnGrid(grid, story.Id, GridDrawing.Floors, "Slab 150").Apply(model, token);
        }
        double ground = d.Stories.Min(s => s.Elevation);
        return model with { Points = [.. model.Points.Select(p => p.Position.Z == ground ? p with { Restraints = Restraint.Fixed } : p)] };
    }
}
