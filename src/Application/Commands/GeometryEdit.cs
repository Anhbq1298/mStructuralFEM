using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Security.Cryptography;

namespace Structural.Application.Commands;

/// <summary>Working copy for one geometry command. New IDs depend only on the model and the edited object,
/// so the same edit gives the same model from every host.</summary>
internal sealed class GeometryEdit
{
    public const double Tolerance = 1e-9;

    private readonly ObjectId seed;
    private readonly HashSet<ObjectId> ids;
    private readonly HashSet<(StoryId, string)> labels;
    private int count;

    public GeometryEdit(PhysicalModel model, ObjectId seed)
    {
        Model = model;
        this.seed = seed;
        ids = model.Objects().Select(o => o.Id).Concat((model.Loads?.ObjectLoads() ?? []).Select(l => l.Id))
            .Concat((model.Loads?.Diaphragm ?? []).Select(l => l.Id)).ToHashSet();
        labels = model.Objects().Select(o => (o.Story, o.Label)).ToHashSet();
    }

    public PhysicalModel Model { get; set; }

    /// <summary>The loads of the working copy. An empty set is stored as none.</summary>
    public LoadAssignments Loads
    {
        get => Model.Loads ?? new();
        set => Model = Model with { Loads = value.IsEmpty ? null : value };
    }

    public PointObject Point(ObjectId id) => Model.Points.FirstOrDefault(p => p.Id == id)
        ?? throw new InvalidDataException("Missing point.");

    public ObjectId NextId()
    {
        Span<byte> data = stackalloc byte[20];
        Span<byte> hash = stackalloc byte[32];
        while (true)
        {
            seed.Value.TryWriteBytes(data);
            BitConverter.TryWriteBytes(data[16..], ++count);
            SHA256.HashData(data, hash);
            var id = new ObjectId(new Guid(hash[..16]));
            if (ids.Add(id)) return id;
        }
    }

    public bool TakeLabel(string label, StoryId story) => labels.Add((story, label));

    public string NextLabel(string prefix, StoryId story)
    {
        int n = 1;
        while (!labels.Add((story, prefix + n))) n++;
        return prefix + n;
    }

    /// <summary>Returns the joint at a position, adding one if needed. A new joint takes the diaphragm its neighbours share.</summary>
    public ObjectId Joint(V3 position, params ReadOnlySpan<ObjectId> neighbours)
    {
        var found = Model.Points.Where(p => (p.Position - position).Length() <= Tolerance).Take(2).ToArray();
        if (found.Length > 1) throw new InvalidDataException("Coincident points. Merge them first.");
        if (found.Length == 1) return found[0].Id;
        var story = Model.Definitions.Stories.Where(s => s.Elevation >= position.Z - Tolerance).MinBy(s => s.Elevation)
            ?? throw new InvalidDataException("A new joint lies above the top story.");
        var near = new List<PointObject>();
        foreach (var id in neighbours) near.Add(Point(id));
        string? diaphragm = near.Count > 0 && near.All(p => p.Story == story.Id && p.Diaphragm == near[0].Diaphragm &&
            Math.Abs(p.Position.Z - position.Z) <= Tolerance) ? near[0].Diaphragm : null;
        var point = new PointObject(NextId(), NextLabel("", story.Id), story.Id, position) { Diaphragm = diaphragm };
        Model = Model with { Points = Model.Points.Add(point) };
        return point.Id;
    }

    /// <summary>Removes joints that this edit left without any object or assignment.</summary>
    public void DropUnused(params IEnumerable<ObjectId> candidates)
    {
        var used = Model.Frames.SelectMany(f => new[] { f.I, f.J }).Concat(Model.Areas.SelectMany(a => a.Corners)).ToHashSet();
        var drop = candidates.Where(id => !used.Contains(id) && Plain(id)).ToHashSet();
        Model = Model with { Points = Model.Points.RemoveAll(p => drop.Contains(p.Id)) };
    }

    public bool Plain(ObjectId id)
    {
        var p = Point(id);
        return p.Restraints == Restraint.Free && p.Springs == null && p.Mass == null && p.Groups.IsDefaultOrEmpty &&
            !Loads.ObjectLoads().Any(l => l.Target == id);
    }

    public void RejectCoincident(params IEnumerable<ObjectId> moved)
    {
        foreach (var id in moved)
        {
            var point = Point(id);
            if (Model.Points.Any(p => p.Id != id && (p.Position - point.Position).Length() <= Tolerance))
            {
                throw new InvalidDataException($"Point {point.Label} would coincide with another point. Merge them instead.");
            }
        }
    }
}
