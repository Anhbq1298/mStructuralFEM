using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Joins two areas that share one full edge and the same assignments.</summary>
public sealed record MergeAreas(ObjectId Member, ObjectId Other) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(MergeAreas);

    private protected override void Edit(GeometryEdit edit)
    {
        var a = Find(edit.Model.Areas);
        var b = edit.Model.Areas.FirstOrDefault(x => x.Id == Other && x.Id != Member)
            ?? throw new InvalidDataException("Choose a second area.");
        static object Common(AreaObject x) =>
            (x.Story, x.Section, x.Role, x.Modifiers, x.LocalAxisDegrees, x.Diaphragm, x.Pier, x.Spandrel);
        if (!Common(a).Equals(Common(b))) throw new InvalidDataException("The areas have different assignments or stories.");
        LoadCarry.MergeEqual(edit, a.Id, b.Id);
        int n = a.Corners.Length;
        int m = b.Corners.Length;
        int edge = Enumerable.Range(0, n).Where(i => Follows(b.Corners, a.Corners[(i + 1) % n], a.Corners[i])).DefaultIfEmpty(-1).First();
        if (edge < 0) throw new InvalidDataException("The areas must share one full edge and run the same way round.");
        var loop = new List<ObjectId>();
        for (int i = 0; i < n; i++) loop.Add(a.Corners[(edge + 1 + i) % n]);
        int start = b.Corners.IndexOf(a.Corners[edge]);
        for (int i = 1; i < m - 1; i++) loop.Add(b.Corners[(start + i) % m]);
        // A corner on a straight edge disappears unless something else still needs it.
        var straight = new List<ObjectId>();
        for (int i = 0; i < loop.Count; i++)
        {
            var before = edit.Point(loop[(i + loop.Count - 1) % loop.Count]).Position;
            var here = edit.Point(loop[i]).Position;
            var after = edit.Point(loop[(i + 1) % loop.Count]).Position;
            if ((here - before).Cross(after - here).Length() <= 1e-10) straight.Add(loop[i]);
        }
        var used = edit.Model.Frames.SelectMany(f => new[] { f.I, f.J })
            .Concat(edit.Model.Areas.Where(x => x.Id != a.Id && x.Id != b.Id).SelectMany(x => x.Corners)).ToHashSet();
        if (straight.FirstOrDefault(used.Contains) is var held && held != default)
        {
            throw new InvalidDataException($"Joint {edit.Point(held).Label} on the merged edge connects other objects.");
        }
        loop.RemoveAll(straight.Contains);
        edit.Model = edit.Model with
        {
            Areas = edit.Model.Areas.Remove(b).Replace(a, a with { Corners = [.. loop] })
        };
        edit.DropUnused(straight);
    }

    private static bool Follows(ImmutableArray<ObjectId> corners, ObjectId first, ObjectId second)
    {
        int i = corners.IndexOf(first);
        return i >= 0 && corners[(i + 1) % corners.Length] == second;
    }
}
