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
        if (model.Loads is { IsEmpty: false })
        {
            bag.Error("MS1203", new("Document", "Loads"), "Assigned loads are not analysed yet. Only self-weight is.");
        }
        if (model.Definitions.MassSource is { Loads.IsDefaultOrEmpty: false } source)
        {
            bag.Error("MS1203", new("MassSource", source.Name), "Mass from loads is not analysed yet.");
        }
        foreach (var section in model.Definitions.ShellSections.Where(s => s.Distribution != null && s.Modeling == ShellModelingType.Membrane))
        {
            bag.Error("MS1203", new("ShellSection", section.Id.Value), "A chosen gravity distribution is not analysed yet.");
        }
        var shells = model.Definitions.ShellSections.ToDictionary(s => s.Id);
        foreach (var area in model.Areas)
        {
            if (area.Role == AreaRole.Opening)
            {
                Reject(area, "Openings are not meshed yet.");
                continue;
            }
            if (!area.Modifiers.Combine(shells[area.Section].Modifiers).IsIsotropic())
            {
                Reject(area, "Directional or transverse shear modifiers are not analysed yet.");
            }
            if (area.LocalAxisDegrees is not (null or 0)) Reject(area, "Rotated shell axes are not analysed yet.");
        }
        if (!model.Definitions.Diaphragms.IsDefault)
        {
            foreach (var item in model.Definitions.Diaphragms.Where(x => x.Rigidity == DiaphragmRigidity.SemiRigid &&
                DefinitionUsage.Find(model, DefinitionKind.Diaphragm, x.Name).Length > 0))
            {
                bag.Error("MS1203", new("Diaphragm", item.Name), "Semi-rigid diaphragms are not analysed yet.");
            }
        }
        return bag.Result();
    }
}
