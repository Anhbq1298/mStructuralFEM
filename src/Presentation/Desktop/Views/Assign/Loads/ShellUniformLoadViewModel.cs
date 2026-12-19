using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ShellUniformLoadViewModel : LoadAssignmentViewModelBase<AreaObject>
{
    public ShellUniformLoadViewModel(FormContext context) : base(context, "shells")
    {
        Direction = Add(new ChoiceField("Direction", DefinitionOptions.Directions, LoadDirection.Gravity));
        Value = Add(new NumericField("Load", Dimension.Pressure, context.Units, initial: 0));
        Refresh();
    }

    public ChoiceField Direction { get; }
    public NumericField Value { get; }
    public override string Help => "A load per area on the whole shell. Gravity is positive downward, global Z positive upward, and local 3 positive along the normal. " +
        "Replace and Delete act on uniform loads in this pattern. The load set of the shell stays and adds to them.";
    protected override IEnumerable<DraftField> Magnitudes => [Direction, Value];
    protected override string? MagnitudeError => Value.Value is null or 0 ? "Enter a load." : null;

    protected override bool Accepts(AreaObject item) => item.Role != AreaRole.Opening;

    protected override IEnumerable<IObjectLoad> Matching(LoadAssignments loads) => loads.AreaUniform.Where(l => l.Pattern == PatternId);

    protected override string Describe(IObjectLoad load)
    {
        var x = (AreaUniformLoad)load;
        return $"{Context.Units.Format(x.Value, Dimension.Pressure)} {Context.Units.Symbol(Dimension.Pressure)}, {x.Direction}";
    }

    protected override ImmutableArray<IModelCommand> Commands() =>
        [new AssignAreaUniformLoad([.. Targets.Select(t => t.Id)], PatternId, Mode.Get<LoadEditMode>(), Direction.Get<LoadDirection>(), Value.Value ?? 0)];
}
