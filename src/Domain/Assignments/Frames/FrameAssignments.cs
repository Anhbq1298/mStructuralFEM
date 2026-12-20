namespace Structural.Core.Domain;

public sealed record FrameAssignments(EndReleases Releases = default, EndLengthOffsets Offsets = default,
    int CardinalPoint = 10, OutputStations? Stations = null)
{
    public string? Error(double length, bool general)
    {
        if (Releases.Unstable())
        {
            return "MS1501 Unstable releases leave an internal rigid movement.";
        }
        if (Releases.I.Components().Concat(Releases.J.Components()).Any(k => k is double s && (!double.IsFinite(s) || s < 0)))
        {
            return "MS1502 Spring stiffness must be finite and nonnegative.";
        }
        if (!(Offsets.I >= 0 && Offsets.J >= 0 && length - Offsets.I - Offsets.J > 1e-10 &&
            Offsets.RigidZoneFactor is >= 0 and <= 1))
        {
            return "MS1502 Invalid end lengths, clear span or rigid-zone factor.";
        }
        if (CardinalPoint is < 1 or > 11 || general && CardinalPoint != 10)
        {
            return "MS1502 Select a cardinal point from 1 to 11. General sections require centroid 10.";
        }
        return Stations is { } stations && !OutputStations.Allows(stations.Count)
            ? $"MS1502 Require {OutputStations.Minimum} to {OutputStations.Maximum} output stations." : null;
    }
}
