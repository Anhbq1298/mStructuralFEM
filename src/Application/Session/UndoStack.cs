using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Application.Sessions;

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
