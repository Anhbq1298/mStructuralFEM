using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Replaces a straight chain of matching frames with one frame. The first one listed keeps its ID.</summary>
public sealed record JoinFrames(ImmutableArray<ObjectId> Members) : GeometryCommand
{
    public override ObjectId Target => Members.IsDefaultOrEmpty ? default : Members[0];
    public override string Name => nameof(JoinFrames);

    private protected override void Edit(GeometryEdit edit)
    {
        if (Members.IsDefault || Members.Length < 2 || Members.Distinct().Count() != Members.Length)
        {
            throw new InvalidDataException("Choose two or more different frames.");
        }
        var lead = Find(edit.Model.Frames);
        var start = edit.Point(lead.I).Position;
        var axis = (edit.Point(lead.J).Position - start).Unit();
        double At(ObjectId id) => (edit.Point(id).Position - start).Dot(axis);
        var chain = Members.Select(id => edit.Model.Frames.FirstOrDefault(f => f.Id == id)
            ?? throw new InvalidDataException("Choose frames only.")).OrderBy(f => At(f.I)).ToArray();
        static object Common(FrameObject f) => (f.Section, f.Factors == null ? new FrameFactors() : f.Factors with { ReleaseI = false },
            f.MassModifier, f.WeightModifier, f.Assignments?.CardinalPoint ?? 10, f.Assignments?.Offsets.RigidZoneFactor ?? 0,
            f.Assignments?.Stations);
        foreach (var f in chain)
        {
            if ((edit.Point(f.J).Position - edit.Point(f.I).Position).Unit().Dot(axis) < 1 - 1e-12)
            {
                throw new InvalidDataException($"Frame {f.Label} is not in line and in the same direction. Reverse or realign it.");
            }
            if (!Common(f).Equals(Common(lead))) throw new InvalidDataException($"Frame {f.Label} has a different section or assignments.");
        }
        var inner = new List<ObjectId>();
        for (int i = 1; i < chain.Length; i++)
        {
            var (before, after) = (chain[i - 1], chain[i]);
            if (before.J != after.I) throw new InvalidDataException($"Frames {before.Label} and {after.Label} do not meet end to end.");
            if (before.Assignments is { } b && (b.Releases.J != default || b.Offsets.J != 0) ||
                after.Assignments is { } a && (a.Releases.I != default || a.Offsets.I != 0) || after.Factors?.ReleaseI == true)
            {
                throw new InvalidDataException("A release or end offset sits at an inner joint. Clear it first.");
            }
            inner.Add(after.I);
        }
        var (first, last) = (chain[0], chain[^1]);
        var settings = first.Assignments ?? last.Assignments;
        if (settings != null)
        {
            settings = settings with
            {
                Releases = new(first.Assignments?.Releases.I ?? default, last.Assignments?.Releases.J ?? default),
                Offsets = settings.Offsets with { I = first.Assignments?.Offsets.I ?? 0, J = last.Assignments?.Offsets.J ?? 0 }
            };
        }
        var gone = Members.ToHashSet();
        var others = edit.Model.Frames.Where(f => !gone.Contains(f.Id)).SelectMany(f => new[] { f.I, f.J })
            .Concat(edit.Model.Areas.SelectMany(a => a.Corners)).ToHashSet();
        if (inner.FirstOrDefault(id => others.Contains(id) || !edit.Plain(id)) is { } busy && busy != default)
        {
            throw new InvalidDataException($"Joint {edit.Point(busy).Label} carries other objects or assignments.");
        }
        var joined = lead with { I = first.I, J = last.J, Story = last.Story, Assignments = settings, Factors = first.Factors };
        if (joined.Story != lead.Story && edit.Model.Objects().Any(o => !gone.Contains(o.Id) && o.Story == joined.Story && o.Label == joined.Label))
        {
            joined = joined with { Label = edit.NextLabel("M", joined.Story) };
        }
        LoadCarry.Join(edit, joined.Id, [.. chain.Select(f => (f.Id, (edit.Point(f.J).Position - edit.Point(f.I).Position).Length()))]);
        edit.Model = edit.Model with
        {
            Frames = [.. edit.Model.Frames.Where(f => f.Id == lead.Id || !gone.Contains(f.Id)).Select(f => f.Id == lead.Id ? joined : f)]
        };
        edit.DropUnused(inner);
    }
}
