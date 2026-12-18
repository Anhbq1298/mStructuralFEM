using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

public static class PointConnectivity
{
    public static IEnumerable<(ObjectId Point, PointConnection Connection)> Enumerate(
        PhysicalModel model, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!model.Links.IsDefaultOrEmpty)
        {
            throw new InvalidDataException("MS1203 Unsupported link connectivity.");
        }
        foreach (var frame in model.Frames)
        {
            token.ThrowIfCancellationRequested();
            yield return (frame.I, new(frame.Id, MemberFamily.Frame, 0));
            yield return (frame.J, new(frame.Id, MemberFamily.Frame, 1));
        }
        foreach (var area in model.Areas)
        {
            for (int i = 0; i < area.Corners.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                yield return (area.Corners[i], new(area.Id, MemberFamily.Shell, i));
            }
        }
    }
}
