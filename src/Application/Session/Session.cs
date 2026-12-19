using Structural.Application.Queries;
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
    // Observers receive a committed snapshot outside the transaction lock on the caller's thread.
    public event Action<PhysicalModel>? ModelChanged;

    public PhysicalModel Document { get; private set; }
    public UndoStack History { get; } = new();
    public VersionedStudy? Output { get; private set; }
    /// <summary>Set by interactive hosts. A finished analysis then blocks edits until Unlock.</summary>
    public bool LockAfterAnalysis { get; init; }
    public bool Locked { get; private set; }
    public event Action? LockChanged;

    // Results stay available. The next edit makes them stale.
    public void Unlock()
    {
        lock (gate)
        {
            if (!Locked) return;
            Locked = false;
        }
        LockChanged?.Invoke();
    }

    private void RequireUnlocked()
    {
        if (Locked) throw new InvalidOperationException("MS1302 The model is locked by its analysis results. Unlock it to edit.");
    }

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
            RequireUnlocked();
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
            RequireUnlocked();
            if (start != revision)
            {
                throw new InvalidOperationException("MS1301 Document changed during the edit.");
            }
            History.Record(snapshot);
            Publish(candidate);
        }
        ModelChanged?.Invoke(candidate);
    }

    public (PhysicalModel Model, VersionedStudy Study) CurrentStudy()
    {
        lock (gate)
        {
            if (Output == null || Output.Version != Document.Version)
            {
                throw new InvalidOperationException("Analyze the current revision before requesting results.");
            }
            return (Document, Output);
        }
    }

    public void Undo() => Navigate(false);
    public void Redo() => Navigate(true);

    private void Navigate(bool redo)
    {
        PhysicalModel restored;
        lock (gate)
        {
            RequireUnlocked();
            restored = History.Move(Document, redo);
            if (ReferenceEquals(Document, restored))
            {
                return;
            }
            Publish(restored);
        }
        ModelChanged?.Invoke(restored);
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
        return await AnalyzeAsync(solver, model => CaseFactory.Study(model, modes, storyPDelta ? Tangent.StoryMass : Tangent.Elastic), token);
    }

    public Task<VersionedStudy?> AnalyzeAsync(IBuildingSolver solver, IAnalysisCase analysis, CancellationToken token = default) =>
        AnalyzeAsync(solver, _ => analysis, token);

    /// <summary>Runs a load case of the document by its displayed name.</summary>
    public Task<VersionedStudy?> AnalyzeAsync(IBuildingSolver solver, string caseName, CancellationToken token = default)
    {
        var cases = Document.WithNames().Definitions.Cases;
        var definition = cases.IsDefault ? null : cases.FirstOrDefault(c => c.Name == caseName);
        return definition == null ? throw new KeyNotFoundException($"Unknown load case {caseName}.")
            : AnalyzeAsync(solver, model => CaseFactory.Static(model, definition), token);
    }

    private async Task<VersionedStudy?> AnalyzeAsync(IBuildingSolver solver, Func<Building, IAnalysisCase> choose, CancellationToken token)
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
        var (study, analysis) = await Task.Run(() =>
        {
            var mesh = Meshing.Build(snapshot, token);
            var selected = choose(mesh);
            return (StudyQuery.Run(mesh, selected, solver, token), selected);
        }, token).ConfigureAwait(false);
        VersionedStudy output;
        lock (gate)
        {
            token.ThrowIfCancellationRequested();
            if (start != revision || current != request || snapshot.Version != Document.Version)
            {
                return null;
            }
            Output = new(snapshot.Version, study)
            {
                CaseName = analysis.Name,
                HasStaticStations = analysis is LinearStaticCase or PDeltaCase
            };
            output = Output;
            Locked = LockAfterAnalysis;
        }
        if (LockAfterAnalysis) LockChanged?.Invoke();
        return output;
    }
}
