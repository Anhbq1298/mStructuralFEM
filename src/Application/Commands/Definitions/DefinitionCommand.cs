using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Edits a shared definition. A matching name is replaced in place, so its references stay valid.</summary>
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
}
