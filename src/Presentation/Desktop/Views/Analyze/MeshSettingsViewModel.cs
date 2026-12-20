using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Turns the automatic mesh on or off and sets its element size.</summary>
internal sealed class MeshSettingsViewModel : DialogViewModelBase
{
    public MeshSettingsViewModel(FormContext context) : base(context)
    {
        var own = context.Model.Definitions.Mesh;
        Automatic = Add(new FlagField("Mesh frames and shells automatically", own != null));
        MaximumSize = Add(new NumericField("Largest element size", Dimension.Distance, context.Units,
            v => v >= 0.01 ? null : "Enter at least 0.01 m.", initial: (own ?? new()).MaximumSize));
        FieldEdited();
    }

    public FlagField Automatic { get; }
    public NumericField MaximumSize { get; }

    protected override void FieldEdited()
    {
        if (MaximumSize != null) MaximumSize.IsEnabled = Automatic.IsChecked == true;
    }

    protected override ImmutableArray<IModelCommand> Commands()
    {
        var next = Automatic.IsChecked == true ? new MeshSettings(MaximumSize.Value!.Value) : null;
        return next == Context.Model.Definitions.Mesh ? [] : [new DefineMesh(next)];
    }

    public override string Help => "One size applies to the whole model. Walls and bending floors are divided into four-sided elements, and frames are divided where they meet them. " +
        "Membrane floors are not meshed and pass their weight to the beams around them. Without the automatic mesh, each frame is one element and each shell is split into triangles. " +
        "Analyze, Mesh Report shows the element count and shape quality.";
}
