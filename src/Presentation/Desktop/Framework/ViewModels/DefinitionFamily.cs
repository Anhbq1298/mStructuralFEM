using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>What the manager needs to know about one kind of definition. Details describe each definition in stored order, on a model that already shows names. Editor takes the key to modify and the key to copy from.</summary>
internal sealed record DefinitionFamily(DefinitionKind Kind, string Help, Func<FormContext, PhysicalModel, IEnumerable<string>> Details,
    Func<string?, string?, FormDescriptor> Editor)
{
    public IEnumerable<DefinitionRow> Rows(FormContext context)
    {
        var d = context.Model.Definitions;
        return d.Keys(Kind).Zip(Details(context, context.Model.WithNames()), (key, detail) => new DefinitionRow(key, d.NameOf(Kind, key), detail));
    }

    /// <summary>Why this item cannot be edited or copied here, or null.</summary>
    public Func<PhysicalModel, string?, string?> Refuse { get; init; } = (_, _) => null;
}
