using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

/// <summary>Finds what refers to a shared definition.</summary>
public static class DefinitionUsage
{
    public static ImmutableArray<ObjectRef> Find(PhysicalModel model, DefinitionKind kind, string name)
    {
        var d = model.Definitions;
        static ObjectRef At(IStructuralObject item) => new(item.GetType().Name, item.Label, item.Story.Value, item.Id);
        IEnumerable<ObjectRef> found = kind switch
        {
            DefinitionKind.Material => d.FrameSections.Where(s => s.Material.Value == name)
                .Select(s => new ObjectRef("FrameSection", s.Id.Value))
                .Concat(d.ShellSections.Where(s => s.Material.Value == name).Select(s => new ObjectRef("ShellSection", s.Id.Value))),
            DefinitionKind.FrameSection => model.Frames.Where(f => f.Section.Value == name).Select(f => At(f)),
            DefinitionKind.ShellSection => model.Areas.Where(a => a.Section.Value == name).Select(a => At(a)),
            DefinitionKind.LinkProperty => model.Links.IsDefault ? [] : model.Links.Where(l => l.Property == name).Select(l => At(l)),
            DefinitionKind.Diaphragm => model.Points.Where(p => p.Diaphragm == name).Select(p => At(p))
                .Concat(model.Areas.Where(a => a.Diaphragm == name).Select(a => At(a))),
            DefinitionKind.GridSystem => [],
            DefinitionKind.Group => model.Objects().Where(o => o.Groups.Contains(name)).Select(At),
            DefinitionKind.Story => model.Objects().Where(o => o.Story.Value == name).Select(At)
                .Concat(d.Stories.Where(s => s.SimilarTo?.Value == name).Select(s => new ObjectRef("Story", s.Id.Value))),
            DefinitionKind.LoadPattern => model.GravityPattern.Value == name ? [new("Document", "Gravity pattern")] : [],
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return [.. found];
    }
}
