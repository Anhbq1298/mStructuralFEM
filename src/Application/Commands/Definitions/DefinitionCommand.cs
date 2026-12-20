using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Edits a shared definition. A matching key is replaced in place, so its references stay valid.</summary>
public abstract record DefinitionCommand : ModelCommand
{
    public override ObjectId Target => default;

    protected static ImmutableArray<T> Put<T>(ImmutableArray<T> items, T item, Func<T, string> name)
    {
        if (items.IsDefault)
        {
            return [item];
        }
        int index = items.Select(name).ToList().IndexOf(name(item));
        return index < 0 ? items.Add(item) : items.SetItem(index, item);
    }

    /// <summary>The names without the entry of one definition. An empty list is stored as none.</summary>
    protected static ImmutableArray<DefinitionName> Without(ImmutableArray<DefinitionName> names, DefinitionKind kind, string key)
    {
        if (names.IsDefault) return names;
        var rest = names.RemoveAll(n => n.Kind == kind && n.Key == key);
        return rest.IsEmpty ? default : rest;
    }
}
