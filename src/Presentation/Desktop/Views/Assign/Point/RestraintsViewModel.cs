using Structural.Application.Commands;
using Structural.Core.Domain;
using CommunityToolkit.Mvvm.Input;

namespace Structural.Hosts.Desktop;

internal sealed class RestraintsViewModel : AssignmentViewModelBase<PointObject>
{
    private static readonly Restraint[] Masks = [Restraint.U1, Restraint.U2, Restraint.U3, Restraint.R1, Restraint.R2, Restraint.R3];

    public RestraintsViewModel(FormContext context) : base(context, "joints")
    {
        Translations = [Add(new FlagField("X  (UX)")), Add(new FlagField("Y  (UY)")), Add(new FlagField("Z  (UZ)"))];
        Rotations = [Add(new FlagField("About X  (RX)")), Add(new FlagField("About Y  (RY)")), Add(new FlagField("About Z  (RZ)"))];
        FixedCommand = Fill(Restraint.Fixed);
        PinnedCommand = Fill(Restraint.U1 | Restraint.U2 | Restraint.U3);
        RollerCommand = Fill(Restraint.U3);
        FreeCommand = Fill(Restraint.Free);
        Refresh();
    }

    public FlagField[] Translations { get; }
    public FlagField[] Rotations { get; }
    public IRelayCommand FixedCommand { get; }
    public IRelayCommand PinnedCommand { get; }
    public IRelayCommand RollerCommand { get; }
    public IRelayCommand FreeCommand { get; }
    public override string Help => "Global directions. A checked direction cannot move. Fixed holds all six, Pinned the three translations, Roller only Z. " +
        "Only the boxes you change are applied. A box with a dash differs between the selected joints.";

    /// <summary>The draft for the preview. Directions that differ are left out.</summary>
    public Restraint Draft => Masks.Where((_, i) => Boxes().ElementAt(i).IsChecked == true).Aggregate(Restraint.Free, (a, b) => a | b);

    private IEnumerable<FlagField> Boxes() => Translations.Concat(Rotations);

    private RelayCommand Fill(Restraint value) => new(() =>
    {
        foreach (var (box, mask) in Boxes().Zip(Masks)) box.IsChecked = value.HasFlag(mask);
    });

    protected override void FieldEdited() => OnPropertyChanged(nameof(Draft));

    protected override void LoadFields()
    {
        foreach (var (box, mask) in Boxes().Zip(Masks)) Load(box, p => p.Restraints.HasFlag(mask));
        OnPropertyChanged(nameof(Draft));
    }

    protected override IEnumerable<IModelCommand> For(PointObject target)
    {
        var value = Restraint.Free;
        foreach (var (box, mask) in Boxes().Zip(Masks))
        {
            if (box.For(target.Restraints.HasFlag(mask))) value |= mask;
        }
        return value == target.Restraints ? [] : [new AssignPointRestraints(target.Id, value)];
    }
}
