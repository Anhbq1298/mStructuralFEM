using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

internal static class FrameSplitter
{
    /// <summary>Cuts a frame at distances from end I. The first part keeps the ID and label.
    /// End conditions stay at the original ends.</summary>
    public static void Split(GeometryEdit edit, FrameObject frame, IEnumerable<double> distances)
    {
        var start = edit.Point(frame.I);
        var end = edit.Point(frame.J);
        var span = end.Position - start.Position;
        double length = span.Length();
        var axis = span.Unit();
        var cuts = new List<double>();
        foreach (double s in distances.Where(s => s > GeometryEdit.Tolerance && s < length - GeometryEdit.Tolerance).Order())
        {
            if (cuts.Count == 0 || s - cuts[^1] > GeometryEdit.Tolerance) cuts.Add(s);
        }
        if (cuts.Count == 0) throw new InvalidDataException($"Nothing divides frame {frame.Label}.");
        ObjectId[] joints = [frame.I, .. cuts.Select(s => edit.Joint(start.Position + axis * s, frame.I, frame.J)), frame.J];
        string prefix = frame.Role(edit.Model.Points.ToDictionary(p => p.Id)) switch
        {
            FrameRole.Column => "C",
            FrameRole.Beam => "B",
            _ => "D"
        };
        var parts = new FrameObject[joints.Length - 1];
        for (int i = 0; i < parts.Length; i++)
        {
            bool first = i == 0;
            bool last = i == parts.Length - 1;
            var settings = frame.Assignments is { } a ? a with
            {
                Releases = new(first ? a.Releases.I : default, last ? a.Releases.J : default),
                Offsets = a.Offsets with { I = first ? a.Offsets.I : 0, J = last ? a.Offsets.J : 0 }
            } : null;
            parts[i] = frame with
            {
                Id = first ? frame.Id : edit.NextId(),
                Label = first ? frame.Label : edit.NextLabel(prefix, frame.Story),
                I = joints[i],
                J = joints[i + 1],
                Assignments = settings,
                Factors = first || frame.Factors == null ? frame.Factors : frame.Factors with { ReleaseI = false },
                SourceLine = first ? frame.SourceLine : 0,
                Metadata = first ? frame.Metadata : null
            };
            var (low, high) = (parts[i].I, parts[i].J);
            if (edit.Model.Frames.Any(f => f.Id != frame.Id && (f.I == low && f.J == high || f.I == high && f.J == low)))
            {
                throw new InvalidDataException($"Another frame already occupies part of {frame.Label}.");
            }
        }
        double[] limits = [0, .. cuts.Select(s => s / length), 1];
        LoadCarry.Split(edit, frame.Id, [.. parts.Select((p, i) => (p.Id, limits[i], limits[i + 1]))]);
        int index = edit.Model.Frames.IndexOf(frame);
        edit.Model = edit.Model with { Frames = edit.Model.Frames.RemoveAt(index).InsertRange(index, parts) };
    }
}
