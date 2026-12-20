using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class SplitShellsViewModel : GeometryViewModelBase<AreaObject>
{
    public SplitShellsViewModel(FormContext context) : base(context, "shells")
    {
        var chosen = context.Selection.Ids;
        var ends = chosen.Select(id => context.Model.Points.FirstOrDefault(p => p.Id == id)).OfType<PointObject>().Take(2).Select(p => p.Position).ToArray();
        NumericField[] Three(V3 at) => [.. Enumerable.Range(0, 3).Select(i => Add(new NumericField("XYZ"[i].ToString(), Dimension.Distance, context.Units, initial: at[i])))];
        First = Three(ends.Length == 2 ? ends[0] : default);
        Second = Three(ends.Length == 2 ? ends[1] : default);
        Refresh();
    }

    public NumericField[] First { get; }
    public NumericField[] Second { get; }
    public override string Help => "Cuts the selected shells along an endless line through two points in their plane. " +
        "Select two joints together with the shells to fill in the points. A concave shell can give more than two parts. Loads stay on every part.";
    public override string? Blocked => base.Blocked ?? ((At(First) - At(Second)).Length() > 1e-9 ? null : "Enter two different points.");

    protected override IEnumerable<IModelCommand> Edits() => Targets.Select(t => new SplitArea(t.Id, At(First), At(Second)));

    private static V3 At(NumericField[] f) => new(f[0].Value ?? 0, f[1].Value ?? 0, f[2].Value ?? 0);
}
