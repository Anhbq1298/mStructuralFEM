using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Sessions;

public sealed class CommandRegistry
{
    private readonly Dictionary<string, Type> commands = new(StringComparer.Ordinal);
    public IReadOnlyCollection<string> Names => commands.Keys;

    public CommandRegistry()
    {
        Register<AddPoint>();
        Register<MovePoint>();
        Register<DeletePoint>();
        Register<DeleteMember>();
        Register<DrawFrame>();
        Register<AssignSection>();
        Register<AssignReleases>();
        Register<AssignFrameSettings>();
        Register<AssignModifiers>();
        Register<AssignRole>();
        Register<DrawFloor>();
        Register<DrawWall>();
        Register<AssignShellSection>();
        Register<AssignAreaBehavior>();
        Register<AssignShellModifiers>();
    }

    public void Register<T>() where T : IModelCommand => commands.Add(typeof(T).Name, typeof(T));

    public Type Resolve(string name) => commands.TryGetValue(name, out var type) ? type :
        throw new InvalidDataException($"MS1300 Unknown command {name}.");

    public PhysicalModel Apply(PhysicalModel model, IModelCommand command, CancellationToken token = default)
    {
        if (Resolve(command.Name) != command.GetType())
        {
            throw new InvalidDataException("MS1300 Command type does not match registration.");
        }
        if (command is not ModelCommand)
        {
            command.Validate(model, token).ThrowIfInvalid();
            var next = command.Apply(model, token);
            next.Validate(token).ThrowIfInvalid();
            return next with { Version = DocVersion.New() };
        }
        return command.Apply(model, token);
    }
}

public sealed class UndoStack
{
    private readonly Stack<PhysicalModel> past = [];
    private readonly Stack<PhysicalModel> future = [];
    public bool CanUndo => past.Count != 0;
    public bool CanRedo => future.Count != 0;

    internal void Record(PhysicalModel document)
    {
        past.Push(document);
        future.Clear();
    }

    internal PhysicalModel Move(PhysicalModel current, bool redo)
    {
        var from = redo ? future : past;
        var to = redo ? past : future;
        if (!from.TryPop(out var restored))
        {
            return current;
        }
        to.Push(current);
        return restored;
    }
}

public sealed record VersionedStudy(DocVersion Version, Study Study);

public sealed class Session
{
    private readonly CommandRegistry registry;
    private readonly object gate = new();
    private long revision;
    private long request;
    public PhysicalModel Document { get; private set; }
    public UndoStack History { get; } = new();
    public VersionedStudy? Output { get; private set; }

    public Session(PhysicalModel document, CommandRegistry? registry = null, CancellationToken token = default)
    {
        document.Validate(token).ThrowIfInvalid();
        Document = document;
        this.registry = registry ?? new CommandRegistry();
    }

    public void Execute(IModelCommand command, CancellationToken token = default) =>
        Execute([command], token);

    // One form submission creates one undo entry. No intermediate snapshot is published.
    public void Execute(ImmutableArray<IModelCommand> commands, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (commands.IsDefaultOrEmpty)
        {
            throw new InvalidDataException("MS1300 Supply an edit.");
        }
        PhysicalModel snapshot;
        long start;
        lock (gate)
        {
            snapshot = Document;
            start = revision;
        }
        if (snapshot.Imported != null)
        {
            throw new InvalidDataException("MS1300 Imported topology is locked.");
        }
        var candidate = snapshot;
        foreach (var command in commands)
        {
            candidate = registry.Apply(candidate, command, token);
        }
        lock (gate)
        {
            token.ThrowIfCancellationRequested();
            if (start != revision)
            {
                throw new InvalidOperationException("MS1301 Document changed during the edit.");
            }
            History.Record(snapshot);
            Publish(candidate);
        }
    }

    public void Undo() => Navigate(false);
    public void Redo() => Navigate(true);

    private void Navigate(bool redo)
    {
        lock (gate)
        {
            var restored = History.Move(Document, redo);
            if (!ReferenceEquals(Document, restored))
            {
                Publish(restored);
            }
        }
    }

    private void Publish(PhysicalModel document)
    {
        revision++;
        Document = document;
        Output = null;
    }

    public async Task<VersionedStudy?> AnalyzeAsync(IBuildingSolver solver, int modes, bool storyPDelta,
        CancellationToken token = default)
    {
        return await AnalyzeAsync(solver, CaseFactory.Study(modes, storyPDelta ? Tangent.StoryMass : Tangent.Elastic), token);
    }

    public async Task<VersionedStudy?> AnalyzeAsync(IBuildingSolver solver, IAnalysisCase analysis,
        CancellationToken token = default)
    {
        PhysicalModel snapshot;
        long start;
        long current;
        lock (gate)
        {
            snapshot = Document;
            start = revision;
            current = ++request;
            Output = null;
        }
        var study = await Task.Run(() =>
        {
            var mesh = Meshing.Build(snapshot, token);
            var output = analysis.Execute(solver, mesh, token);
            return new Study(mesh, output.Response, analysis.Request().Stiffness == Tangent.StoryMass) { SpectrumPeaks = output.Peaks };
        }, token).ConfigureAwait(false);
        lock (gate)
        {
            token.ThrowIfCancellationRequested();
            if (start != revision || current != request || snapshot.Version != Document.Version)
            {
                return null;
            }
            Output = new(snapshot.Version, study);
            return Output;
        }
    }
}
