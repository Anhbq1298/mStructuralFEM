using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Reports valid data that the current compiler or solver cannot use. Such models can be saved.</summary>
public static class AnalysisSupport
{
    public static ValidationResult Check(PhysicalModel model)
    {
        var bag = new DiagnosticBag();
        void Reject(IStructuralObject item, string message) =>
            bag.Error("MS1203", new(item.GetType().Name, item.Label, item.Story.Value, item.Id), message);
        if (model.Imported?.Input != null)
        {
            foreach (var point in model.Points.Where(p => p.Springs != null || p.Mass != null))
            {
                Reject(point, "A prepared model has its own equations and mass, so it takes no joint springs or added mass.");
            }
        }
        var bars = model.Definitions.FrameSections.Where(s => s.Behavior == FrameBehavior.Truss).Select(s => s.Id).ToHashSet();
        foreach (var bar in model.Frames.Where(f => bars.Contains(f.Section)))
        {
            if (bar.Factors?.ReleaseI == true || bar.Assignments is { } a && (a.Releases != default || a.Offsets != default || a.CardinalPoint != 10))
            {
                Reject(bar, "A truss member takes no releases, end offsets or insertion point.");
            }
        }
        if (model.Loads is { } loads)
        {
            var loaded = loads.FrameConcentrated.Select(l => l.Target).Concat(loads.FrameDistributed.Select(l => l.Target)).ToHashSet();
            foreach (var bar in model.Frames.Where(f => bars.Contains(f.Section) && loaded.Contains(f.Id)))
            {
                Reject(bar, "A truss member takes loads at its joints only.");
            }
            var joints = model.Points.ToDictionary(p => p.Id);
            foreach (var move in loads.PointDisplacements)
            {
                double[] values = [move.Translation.X, move.Translation.Y, move.Translation.Z, move.Rotation.X, move.Rotation.Y, move.Rotation.Z];
                if (values.Where((v, i) => v != 0 && ((int)joints[move.Target].Restraints & (1 << i)) == 0).Any())
                {
                    Reject(joints[move.Target], "A prescribed movement needs a restraint in the same direction.");
                }
            }
        }
        if (model.Definitions.MassSource is { Loads.IsDefaultOrEmpty: false } source && model.Imported?.Input != null)
        {
            bag.Error("MS1203", new("MassSource", source.Name), "A prepared model brings its own mass, so loads cannot add to it.");
        }
        if (model.Definitions.Mesh != null && model.Imported != null)
        {
            bag.Error("MS1203", new("Document", "Mesh"), "A model with an imported mesh cannot use the automatic mesh.");
        }
        var points = model.Points.ToDictionary(p => p.Id, p => p.Position);
        var shells = model.Definitions.ShellSections.ToDictionary(s => s.Id);
        foreach (var area in model.Areas)
        {
            if (area.Role == AreaRole.Opening)
            {
                if (model.Definitions.Mesh == null) Reject(area, "Openings need the automatic mesh.");
                continue;
            }
            if (!area.Modifiers.Combine(shells[area.Section].Modifiers).IsIsotropic())
            {
                Reject(area, "Directional or transverse shear modifiers are not analysed yet.");
            }
            if (model.Definitions.Mesh == null && model.Imported == null && !area.Corners.IsDefaultOrEmpty &&
                (area.Corners.Length > 4 || !AreaOutline.IsConvex([.. area.Corners.Select(c => points[c])])))
            {
                Reject(area, "Shells with more than four corners or a concave outline need the automatic mesh.");
            }
        }
        if (!model.Definitions.Diaphragms.IsDefault)
        {
            foreach (var item in model.Definitions.Diaphragms.Where(x => x.Rigidity == DiaphragmRigidity.SemiRigid &&
                DefinitionUsage.Find(model, DefinitionKind.Diaphragm, x.Name).Length > 0))
            {
                // A meshed floor brings its own stiffness in plane. A membrane floor is not meshed, so it has none to give.
                if (model.Definitions.Mesh != null && !model.Areas.Any(a => a.Diaphragm == item.Name && a.Role == AreaRole.Floor &&
                    shells[a.Section].Modeling == ShellModelingType.Membrane)) continue;
                bag.Error("MS1203", new("Diaphragm", item.Name), "Semi-rigid diaphragms need the automatic mesh and shell floors.");
            }
        }
        return bag.Result();
    }
}
