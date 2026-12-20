using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Creates a blank model in a new window. The open model does not change.</summary>
internal sealed class NewModelViewModel : DialogViewModelBase
{
    private readonly Action<PhysicalModel> open;

    public NewModelViewModel(FormContext context, Action<PhysicalModel> open) : base(context)
    {
        this.open = open;
        Stories = Add(new NumericField("Stories above base", Dimension.None, context.Units, v => v % 1 == 0 && v is >= 1 and <= 200 ? null : "Enter a whole number from 1 to 200.", initial: 3));
        Height = Add(new NumericField("Typical height", Dimension.Distance, context.Units, NumericField.Positive, initial: 3));
    }

    public NumericField Stories { get; }
    public NumericField Height { get; }
    public override string Help => "Opens a blank model in its own window. It has one concrete, two frame sections, a slab and a wall section.";
    // A locked model does not stop the user from starting another one.
    public override string? Blocked => Fields.Any(f => f.Error != null) ? "Correct the marked fields." : null;
    protected override string Unchanged => "Opened.";

    protected override ImmutableArray<IModelCommand> Commands()
    {
        open(BlankModel.Create((int)Stories.Value!.Value, Height.Value!.Value));
        return [];
    }
}
