using Structural.Core.Domain;

namespace Structural.Application.Commands;

public abstract record GeometryCommand : ModelCommand
{
    private protected abstract void Edit(GeometryEdit edit);

    protected sealed override PhysicalModel Change(PhysicalModel document)
    {
        var edit = new GeometryEdit(document, Target);
        Edit(edit);
        return edit.Model;
    }
}
