using Structural.Application.Commands;
using Structural.Core.Domain;
using CommunityToolkit.Mvvm.Input;

namespace Structural.Hosts.Desktop;

internal sealed class ShellModifiersViewModel : AssignmentViewModelBase<AreaObject>
{
    private static readonly string[] Titles = ["Membrane f11", "Membrane f22", "Membrane f12", "Bending m11", "Bending m22",
        "Bending m12", "Shear v13", "Shear v23", "Mass", "Weight"];

    public ShellModifiersViewModel(FormContext context) : base(context, "shells")
    {
        Items = [.. Titles.Select((title, i) => Add(new NumericField(title, Dimension.None, context.Units,
            i < 8 ? NumericField.Positive : NumericField.Nonnegative)))];
        OnesCommand = new RelayCommand(() =>
        {
            foreach (var item in Items) item.Text = "1";
        });
        Refresh();
    }

    public NumericField[] Items { get; }
    public IRelayCommand OnesCommand { get; }
    public override string Help => "Factors on the stiffness of the selected shells. They multiply the factors of the section. Values that differ by " +
        "direction, and shear factors, can be stored but not analysed yet.";

    protected override bool Accepts(AreaObject item) => item.Role != AreaRole.Opening;

    protected override void LoadFields()
    {
        for (int i = 0; i < Items.Length; i++)
        {
            int index = i;
            Load(Items[i], a => a.Modifiers.Components()[index]);
        }
    }

    protected override IEnumerable<IModelCommand> For(AreaObject target)
    {
        var v = target.Modifiers.Components().Select((x, i) => Items[i].For(x) ?? x).ToArray();
        var next = new ShellModifiers(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9]);
        return next == target.Modifiers ? [] : [new AssignAreaModifiers(target.Id, next)];
    }
}
