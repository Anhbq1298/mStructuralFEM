namespace Structural.Core.Domain;

public static class ModelObjects
{
    public static IEnumerable<IStructuralObject> Objects(this PhysicalModel model)
    {
        IEnumerable<IStructuralObject> items = model.Points.Cast<IStructuralObject>().Concat(model.Frames).Concat(model.Areas);
        return (model.Links.IsDefaultOrEmpty ? items : items.Concat(model.Links)).Where(item => item != null);
    }
}
