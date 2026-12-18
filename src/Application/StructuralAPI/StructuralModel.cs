using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.StructuralAPI;

/// <summary>Preview API over one editing session. Object IDs survive label changes.</summary>
public sealed class StructuralModel(Session session)
{
    public PhysicalModel Snapshot => session.Document;
    public PointObjects PointObj { get; } = new(session);
    public FrameObjects FrameObj { get; } = new(session);
    public AreaObjects AreaObj { get; } = new(session);

    public void Execute(ImmutableArray<IModelCommand> batch, CancellationToken token = default) =>
        session.Execute(batch, token);

    public void Undo() => session.Undo();
    public void Redo() => session.Redo();
}

public abstract class ObjectService<T>(Session session) where T : StructuralObject
{
    protected abstract ImmutableArray<T> Items(PhysicalModel model);

    public ImmutableArray<ObjectId> GetIds() =>
        Items(session.Document).Select(item => item.Id).ToImmutableArray();

    public T Get(ObjectId id) => Items(session.Document).FirstOrDefault(item => item.Id == id)
        ?? throw new KeyNotFoundException($"Unknown {typeof(T).Name} ID {id}.");

    protected void Apply(IModelCommand edit, CancellationToken token) => session.Execute(edit, token);
}

public sealed class PointObjects(Session session) : ObjectService<PointObject>(session)
{
    protected override ImmutableArray<PointObject> Items(PhysicalModel model) => model.Points;

    public void SetPosition(ObjectId id, V3 position, CancellationToken token = default) =>
        Apply(new MovePoint(id, position), token);
}

public sealed class FrameObjects(Session session) : ObjectService<FrameObject>(session)
{
    protected override ImmutableArray<FrameObject> Items(PhysicalModel model) => model.Frames;

    public (ObjectId I, ObjectId J) GetPoints(ObjectId id)
    {
        var frame = Get(id);
        return (frame.I, frame.J);
    }

    public FrameSectionId GetSection(ObjectId id) => Get(id).Section;

    public void SetSection(ObjectId id, FrameSectionId section, CancellationToken token = default) =>
        Apply(new AssignSection(id, section), token);
}

public sealed class AreaObjects(Session session) : ObjectService<AreaObject>(session)
{
    protected override ImmutableArray<AreaObject> Items(PhysicalModel model) => model.Areas;

    public ImmutableArray<ObjectId> GetPoints(ObjectId id) => Get(id).Corners;
    public ShellSectionId GetProperty(ObjectId id) => Get(id).Section;

    public void SetProperty(ObjectId id, ShellSectionId section, CancellationToken token = default) =>
        Apply(new AssignShellSection(id, section), token);
}
