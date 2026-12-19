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
        foreach (var point in model.Points)
        {
            if (point.Springs != null) Reject(point, "Joint springs are not analysed yet.");
            if (point.Mass != null) Reject(point, "Added joint mass is not analysed yet.");
        }
        if (model.Loads is { } loads && (!loads.Diaphragm.IsEmpty || loads.ObjectLoads().Any(l => l is not PointForce)))
        {
            bag.Error("MS1203", new("Document", "Loads"), "Only self-weight and joint forces are analysed. Other assigned loads are not analysed yet.");
        }
        var bars = model.Definitions.FrameSections.Where(s => s.Behavior == FrameBehavior.Truss).Select(s => s.Id).ToHashSet();
        foreach (var bar in model.Frames.Where(f => bars.Contains(f.Section)))
        {
            if (bar.Factors?.ReleaseI == true || bar.Assignments is { } a && (a.Releases != default || a.Offsets != default || a.CardinalPoint != 10))
            {
                Reject(bar, "A truss member takes no releases, end offsets or insertion point.");
            }
        }
        if (model.Definitions.MassSource is { Loads.IsDefaultOrEmpty: false } source)
        {
            bag.Error("MS1203", new("MassSource", source.Name), "Mass from loads is not analysed yet.");
        }
        foreach (var section in model.Definitions.ShellSections.Where(s => s.Distribution != null && s.Modeling == ShellModelingType.Membrane))
        {
            bag.Error("MS1203", new("ShellSection", section.Id.Value), "A chosen gravity distribution is not analysed yet.");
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
            if (area.LocalAxisDegrees is not (null or 0)) Reject(area, "Rotated shell axes are not analysed yet.");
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
