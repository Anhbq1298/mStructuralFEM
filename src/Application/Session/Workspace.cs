using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Core.Domain;
namespace Structural.Application.Sessions;

public sealed class Workspace(ISolver solver)
{
    readonly Stack<Structure> undo = new(), redo = new();
    public Structure Model { get; private set; } = Structure.Sample;
    public Result? Output
    {
        get; private set;
    }
    public void Reset(Structure m)
    {
        m.Check();
        undo.Clear();
        redo.Clear();
        Model = m;
        Output = null;
    }
    public void Edit(Structure m) => Execute(new TrussEdit(m));

    public void Execute(IModelCommand<Structure> command)
    {
        var updated = command.Apply(Model);
        undo.Push(Model);
        redo.Clear();
        Model = updated;
        Output = null;
    }
    public void Undo() => Move(undo, redo);
    public void Redo() => Move(redo, undo);
    void Move(Stack<Structure> from, Stack<Structure> to)
    {
        if (from.TryPop(out var m))
        {
            to.Push(Model);
            Model = m;
            Output = null;
        }
    }
    public async Task Run(CancellationToken token)
    {
        var snapshot = Model;
        Output = null;
        var result = await Task.Run(() => solver.Solve(snapshot, token), token);
        token.ThrowIfCancellationRequested();
        if (snapshot == Model)
            Output = result;
    }
}
