using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Edits the manual lateral load of one diaphragm, story and pattern. N and N m in global axes.</summary>
public sealed record AssignDiaphragmLoad(string Diaphragm, StoryId Story, LoadPatternId Pattern, LoadEditMode Mode, double FX = 0, double FY = 0,
    double MZ = 0, DiaphragmLoadPoint Point = DiaphragmLoadPoint.CentreOfMass, double X = 0, double Y = 0) : GeometryCommand
{
    public override ObjectId Target => default;
    public override string Name => nameof(AssignDiaphragmLoad);

    private protected override void Edit(GeometryEdit edit)
    {
        var kept = edit.Loads.Diaphragm;
        if (Mode != LoadEditMode.Add)
        {
            kept = kept.RemoveAll(l => l.Diaphragm == Diaphragm && l.Story == Story && l.Pattern == Pattern);
            if (Mode == LoadEditMode.Delete && kept.Length == edit.Loads.Diaphragm.Length) throw new InvalidDataException("No matching load to delete.");
        }
        if (Mode != LoadEditMode.Delete) kept = kept.Add(new(edit.NextId(), Diaphragm, Story, Pattern, FX, FY, MZ, Point, X, Y));
        edit.Loads = edit.Loads with { Diaphragm = kept };
    }
}
