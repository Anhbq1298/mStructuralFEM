using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.StructuralAPI;

public abstract class ObjectService<T>(Session session) where T : class, IStructuralObject
{
    protected PhysicalModel Snapshot => session.Document;

    protected abstract ImmutableArray<T> Items(PhysicalModel model);

    public ImmutableArray<ObjectId> GetIds() =>
        Items(session.Document).Select(item => item.Id).ToImmutableArray();

    public T Get(ObjectId id) => Items(session.Document).FirstOrDefault(item => item.Id == id)
        ?? throw new KeyNotFoundException($"Unknown {typeof(T).Name} ID {id}.");

    protected void Apply(IModelCommand edit, CancellationToken token) => session.Execute(edit, token);
}
