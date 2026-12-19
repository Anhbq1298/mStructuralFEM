using Structural.Core.Diagnostics;
using CommunityToolkit.Mvvm.Messaging;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Viewport;

/// <summary>The selected objects in the order they were picked. A SelectionChanged message selects one object.</summary>
public sealed class SelectionService
{
    public ImmutableArray<ObjectId> Ids { get; private set; } = [];
    public event Action? Changed;

    public SelectionService(IMessenger messenger) =>
        messenger.Register<SelectionService, SelectionChanged>(this, static (service, message) => service.Set([message.Id]));

    public bool Contains(ObjectId id) => Ids.Contains(id);

    public void Set(IEnumerable<ObjectId> ids)
    {
        ImmutableArray<ObjectId> next = [.. ids.Distinct()];
        if (next.SequenceEqual(Ids)) return;
        Ids = next;
        Changed?.Invoke();
    }

    public void Toggle(ObjectId id) => Set(Contains(id) ? Ids.Remove(id) : Ids.Add(id));

    public void Add(IEnumerable<ObjectId> ids) => Set(Ids.Concat(ids));
}
