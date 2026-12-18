using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Sessions;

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
