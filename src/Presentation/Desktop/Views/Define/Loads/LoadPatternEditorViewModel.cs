using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class LoadPatternEditorViewModel : DefinitionViewModelBase
{
    public LoadPatternEditorViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.LoadPattern, original, source, "LIVE", context.Model.Definitions.LoadPatterns.Select(p => p.Id.Value))
    {
        var own = context.Model.Definitions.LoadPatterns.FirstOrDefault(p => p.Id.Value == (original ?? source));
        others = context.Model.Definitions.LoadPatterns.Where(p => p.Id.Value != original && p.SelfWeightMultiplier != 0).Select(p => p.Id.Value).ToArray();
        Type = Add(new ChoiceField("Type", EnumOptions.Of<LoadPatternType>(), own?.Type ?? LoadPatternType.Live));
        SelfWeight = Add(new NumericField("Self-weight multiplier", Dimension.None, context.Units, NumericField.Nonnegative, initial: original == null ? 0 : own!.SelfWeightMultiplier));
        Twice = Add(new FlagField("Count self-weight in more than one pattern"));
    }

    private readonly string[] others;
    public ChoiceField Type { get; }
    public NumericField SelfWeight { get; }
    public FlagField Twice { get; }
    protected override string? Problem => SelfWeight.Value > 0 && others.Length > 0 && Twice.IsChecked != true
        ? $"{others[0]} already carries self-weight. Tick the box to count it again." : null;

    protected override IModelCommand Define() => new DefineLoadPattern(new(new(NewName), Type.Get<LoadPatternType>(), SelfWeight.Value!.Value));
    public override string Help => "The self-weight multiplier adds the weight of all elements to this pattern. Use 1 in one pattern only, or the weight counts twice.";
}
