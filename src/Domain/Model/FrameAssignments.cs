namespace Structural.Core.Domain;

// Null means tied, zero means free, a positive value is spring stiffness in SI.
public readonly record struct EndFixity(double? P = null, double? V2 = null, double? V3 = null,
    double? T = null, double? M2 = null, double? M3 = null)
{
    public double?[] Components() => [P, V2, V3, T, M2, M3];
}

public readonly record struct EndReleases(EndFixity I = default, EndFixity J = default)
{
    public static EndReleases PinnedI => new(new(M2: 0, M3: 0));

    public bool Unstable()
    {
        static bool Plane(double? vi, double? vj, double? mi, double? mj) =>
            vi == 0 && vj == 0 || (vi == 0 || vj == 0) && mi == 0 && mj == 0;

        return I.P == 0 && J.P == 0 || I.T == 0 && J.T == 0 ||
            Plane(I.V2, J.V2, I.M3, J.M3) || Plane(I.V3, J.V3, I.M2, J.M2);
    }
}

public readonly record struct EndLengthOffsets(double I = 0, double J = 0, double RigidZoneFactor = 0);
public sealed record OutputStations(int Count = 2);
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
        return Stations?.Count is < 2 or > 10001 ? "MS1502 Require 2 to 10001 output stations." : null;
    }
}
