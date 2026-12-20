using Structural.Application.Commands;
using Structural.Core.Domain;
using CommunityToolkit.Mvvm.Input;

namespace Structural.Hosts.Desktop;

internal sealed class FrameModifiersViewModel : AssignmentViewModelBase<FrameObject>
{
    private static readonly string[] Titles = ["Axial area", "Shear area 2", "Shear area 3", "Torsion J", "Inertia 22", "Inertia 33", "Mass", "Weight"];

    public FrameModifiersViewModel(FormContext context) : base(context, "frames")
    {
        Items = [.. Titles.Select((title, i) => Add(new NumericField(title, Dimension.None, context.Units,
            i < 6 ? NumericField.Positive : NumericField.Nonnegative)))];
        OnesCommand = new RelayCommand(() =>
        {
            foreach (var item in Items) item.Text = "1";
        });
        Refresh();
    }

    public NumericField[] Items { get; }
    public IRelayCommand OnesCommand { get; }
    public override string Help => "Factors on the section properties of the selected frames. They multiply the factors of the section. " +
        "Only the values you change are applied.";

    private static double[] Own(FrameObject frame)
    {
        var f = frame.Factors ?? new();
        return [f.Axial, f.ShearY, f.ShearZ, f.Torsion, f.Iy, f.Iz, frame.MassModifier ?? 1, frame.WeightModifier ?? 1];
    }

    protected override void LoadFields()
    {
        for (int i = 0; i < Items.Length; i++)
        {
            int index = i;
            Load(Items[i], f => Own(f)[index]);
        }
    }

    protected override IEnumerable<IModelCommand> For(FrameObject target)
    {
        var own = Own(target);
        var v = own.Select((x, i) => Items[i].For(x) ?? x).ToArray();
        if (!own.Take(6).SequenceEqual(v.Take(6)))
        {
            yield return new AssignModifiers(target.Id, (target.Factors ?? new()) with
            {
                Axial = v[0], ShearY = v[1], ShearZ = v[2], Torsion = v[3], Iy = v[4], Iz = v[5]
            });
        }
        if (own[6] != v[6] || own[7] != v[7])
        {
            yield return new AssignFrameMassWeight(target.Id, v[6] == 1 ? null : v[6], v[7] == 1 ? null : v[7]);
        }
    }
}
