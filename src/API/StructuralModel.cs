using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.StructuralAPI;

/// <summary>Preview API over one editing session. Object IDs survive label changes.</summary>
public sealed class StructuralModel(Session session)
{
    public event Action<PhysicalModel> ModelChanged
    {
        add => session.ModelChanged += value;
        remove => session.ModelChanged -= value;
    }

    public PhysicalModel Snapshot => session.Document;
    public PointObjects PointObj { get; } = new(session);
    public FrameObjects FrameObj { get; } = new(session);
    public AreaObjects AreaObj { get; } = new(session);

    public AnalysisService Analyze { get; } = new(session);
    public ResultQueries Results { get; } = new(session);

    public void Execute(ImmutableArray<IModelCommand> batch, CancellationToken token = default) =>
        session.Execute(batch, token);

    public void Undo() => session.Undo();
    public void Redo() => session.Redo();
}
