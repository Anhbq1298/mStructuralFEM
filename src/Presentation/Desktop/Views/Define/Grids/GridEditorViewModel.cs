using CommunityToolkit.Mvvm.Input;
using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class GridEditorViewModel : DefinitionViewModelBase
{
    private readonly GridSystem? own;

    public GridEditorViewModel(FormContext context, string? original, string? source) : base(context, DefinitionKind.GridSystem, original, source, "G1",
        (context.Model.Definitions.Grids.IsDefault ? [] : context.Model.Definitions.Grids).Select(g => g.Name))
    {
        own = context.Model.Definitions.Grids.IsDefault ? null : context.Model.Definitions.Grids.FirstOrDefault(g => g.Name == (original ?? source));
        X = Add(new NumericField("Origin X", Dimension.Distance, context.Units, initial: own?.X ?? 0));
        Y = Add(new NumericField("Origin Y", Dimension.Distance, context.Units, initial: own?.Y ?? 0));
        Angle = Add(new NumericField("Rotation, deg", Dimension.None, context.Units, initial: own?.RotationDegrees ?? 0));
        XLines = [.. Lines(GridAxis.X).Select(Row), Row(null)];
        YLines = [.. Lines(GridAxis.Y).Select(Row), Row(null)];
        AddXCommand = new RelayCommand(() =>
        {
            XLines = [.. XLines, Row(null)];
            OnPropertyChanged(nameof(XLines));
        });
        AddYCommand = new RelayCommand(() =>
        {
            YLines = [.. YLines, Row(null)];
            OnPropertyChanged(nameof(YLines));
        });
    }

    public NumericField X { get; }
    public NumericField Y { get; }
    public NumericField Angle { get; }
    public GridRow[] XLines { get; private set; }
    public GridRow[] YLines { get; private set; }
    public IRelayCommand AddXCommand { get; }
    public IRelayCommand AddYCommand { get; }
    public string Unit => Context.Units.Symbol(Dimension.Distance);
    public override string Help => "X lines cross the local X axis at their ordinate, and Y lines cross the local Y axis. Rotation is counter-clockwise about the origin. " +
        "Clear the label and the ordinate of a row to remove the line. Changing a grid does not move objects drawn on it.";
    protected override string? Problem => XLines.Concat(YLines).Any(r => r.IsHalf) ? "Give each line a label and an ordinate, or clear both."
        : new[] { XLines, YLines }.Any(rows => rows.Where(r => !r.IsBlank).GroupBy(r => r.Label.Text.Trim()).Any(g => g.Count() > 1)) ? "Two lines of one direction have the same label."
        : XLines.Concat(YLines).All(r => r.IsBlank) ? "Enter at least one line." : null;

    private IEnumerable<GridLine> Lines(GridAxis axis) => own?.Lines.Where(l => l.Axis == axis) ?? [];

    private GridRow Row(GridLine? line) => new(Add(new TextField("Label", line?.Label ?? "", true)),
        Add(new NumericField("Ordinate", Dimension.Distance, Context.Units, optional: true, initial: line?.Ordinate)), Add(new FlagField("Bubble at end", line?.BubbleAtEnd ?? true)));

    protected override void UnitsRefreshed() => OnPropertyChanged(nameof(Unit));

    protected override IModelCommand Define()
    {
        // A line keeps its hidden state, which has no field here.
        IEnumerable<GridLine> Read(GridRow[] rows, GridAxis axis) => rows.Where(r => !r.IsBlank).Select(r => new GridLine(r.Label.Text.Trim(), axis, r.Ordinate.Value!.Value,
            Lines(axis).FirstOrDefault(l => l.Label == r.Label.Text.Trim())?.Visible ?? true, r.AtEnd.IsChecked == true));
        return new DefineGridSystem(new(NewName, X.Value!.Value, Y.Value!.Value, Angle.Value!.Value, [.. Read(XLines, GridAxis.X), .. Read(YLines, GridAxis.Y)]));
    }
}
