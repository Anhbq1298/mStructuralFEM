using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class LinkPropertyViewModel : DefinitionViewModelBase
{
    public LinkPropertyViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.LinkProperty, original, source, "LINK", All(context.Model).Select(l => l.Name))
    {
        var own = All(context.Model).FirstOrDefault(l => l.Name == (original ?? source)) ?? new("");
        var k = own.Components();
        Translations = [.. new[] { "U1  (axial)", "U2", "U3" }.Select((n, i) => Add(new NumericField(n, new(1, -1), context.Units, NumericField.Nonnegative, initial: k[i])))];
        Rotations = [.. new[] { "R1  (torsion)", "R2", "R3" }.Select((n, i) => Add(new NumericField(n, Dimension.Moment, context.Units, NumericField.Nonnegative, initial: k[i + 3])))];
        Color = Add(new TextField("Display color, such as #4477AA", own.Color ?? "", true));
    }

    public NumericField[] Translations { get; }
    public NumericField[] Rotations { get; }
    public TextField Color { get; }
    protected override string? Problem => Translations.Concat(Rotations).All(f => f.Value is null or 0) ? "Enter at least one stiffness." : null;

    protected override IModelCommand Define()
    {
        double[] k = [.. Translations.Concat(Rotations).Select(f => f.Value!.Value)];
        return new DefineLinkProperty(new(NewName, k[0], k[1], k[2], k[3], k[4], k[5]) { Color = ColorOf(Color) });
    }

    public override string Help => "Linear stiffness of a link in its local axes. Rotational stiffness is per radian. Link objects cannot be drawn or analysed yet.";

    private static IEnumerable<LinkProperty> All(PhysicalModel model) => model.Definitions.LinkProperties.IsDefault ? [] : model.Definitions.LinkProperties;
}
