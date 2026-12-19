using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>What the manager needs to know about one kind of definition. Editor takes the name to modify and the name to copy from.</summary>
internal sealed record DefinitionFamily(DefinitionKind Kind, string Help, Func<FormContext, IEnumerable<DefinitionRow>> Rows,
    Func<string?, string?, FormDescriptor> Editor)
{
    /// <summary>Why this item cannot be edited or copied here, or null.</summary>
    public Func<PhysicalModel, string?, string?> Refuse { get; init; } = (_, _) => null;
}
