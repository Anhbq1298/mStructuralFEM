using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>A form that changes the shape of the model. The draft stays after Apply.</summary>
internal abstract class GeometryViewModelBase<T>(FormContext context, string plural) : AssignmentViewModelBase<T>(context, plural)
    where T : class, IStructuralObject
{
    protected PhysicalModel Before { get; private set; } = context.Model;

    /// <summary>The targets in the order they were selected.</summary>
    protected ImmutableArray<ObjectId> Chosen
    {
        get
        {
            var ids = Targets.Select(t => t.Id).ToHashSet();
            return [.. Context.Selection.Ids.Where(ids.Contains)];
        }
    }

    protected abstract IEnumerable<IModelCommand> Edits();

    protected override string Done
    {
        get
        {
            static string Count(int change, string name) => change == 0 ? "" : $"{change:+#;-#} {name}";
            var m = Context.Model;
            var parts = new[] { Count(m.Points.Length - Before.Points.Length, "joints"), Count(m.Frames.Length - Before.Frames.Length, "frames"),
                Count(m.Areas.Length - Before.Areas.Length, "shells") }.Where(x => x.Length > 0).ToArray();
            return parts.Length == 0 ? "Done." : $"Done. {string.Join(", ", parts)}.";
        }
    }

    protected override void LoadFields() { }

    protected override IEnumerable<IModelCommand> For(T target) => [];

    protected override ImmutableArray<IModelCommand> Commands()
    {
        Before = Context.Model;
        return [.. Edits()];
    }

    protected override void Committed() => Refresh();

    protected static string? Whole(double v) => v % 1 == 0 && v is >= 1 and <= 1000 ? null : "Enter a whole number from 1 to 1000.";
}
