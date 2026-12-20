using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>A rigid copy. Turn is the plan rotation, or twice the line angle for a mirror, in radians.</summary>
internal sealed record CopyTransform(Func<V3, V3> Map, double Turn = 0, bool Mirror = false)
{
    /// <summary>Turns or mirrors a direction, without moving it.</summary>
    public V3 Vector(V3 v)
    {
        if (Turn == 0 && !Mirror) return v;
        var (sin, cos) = Math.SinCos(Turn);
        return Mirror ? new(v.X * cos + v.Y * sin, v.X * sin - v.Y * cos, v.Z) : new(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos, v.Z);
    }

    public double Direction(double angle) => Mirror ? Turn - angle : Turn + angle;

    public FrameObject Orient(FrameObject frame, V3 axis)
    {
        double angle = frame.Factors?.Angle ?? 0;
        if (Conventions.IsVertical(axis.Unit()))
        {
            // Local 2 starts at global X. It turns clockwise in plan when the frame points down.
            double sign = axis.Z > 0 ? 1 : -1;
            angle = sign * Direction(sign * angle);
        }
        else if (Mirror)
        {
            angle = -angle;
        }
        angle = Math.IEEERemainder(angle, 2 * Math.PI);
        if (Math.Abs(angle) < 1e-12) angle = 0;
        if (angle != (frame.Factors?.Angle ?? 0)) frame = frame with { Factors = (frame.Factors ?? new()) with { Angle = angle } };
        if (Mirror && frame.Assignments is { } settings)
        {
            frame = frame with { Assignments = settings with { CardinalPoint = InsertionPoint.Mirror(settings.CardinalPoint) } };
        }
        return frame;
    }

    public AreaObject Orient(AreaObject area)
    {
        if (Turn == 0 && !Mirror || area.Role == AreaRole.Opening) return area;
        double angle = area.LocalAxisDegrees ?? 0;
        if (area.IsWall) angle = Mirror ? -angle : angle;
        else if (area.LocalAxisDegrees != null || !area.Modifiers.IsIsotropic()) angle = Direction(angle * Math.PI / 180) * 180 / Math.PI;
        return angle == (area.LocalAxisDegrees ?? 0) ? area : area with { LocalAxisDegrees = angle };
    }

    public PointObject Orient(PointObject point)
    {
        bool axes = Math.Abs(Math.Sin(Turn)) < 1e-12;
        static bool Same(double[] v) => v[0] == v[1] && v[3] == v[4];
        bool restraint = point.Restraints.HasFlag(Restraint.U1) == point.Restraints.HasFlag(Restraint.U2) &&
            point.Restraints.HasFlag(Restraint.R1) == point.Restraints.HasFlag(Restraint.R2);
        if (!axes && !(restraint && Same(point.Springs?.Components() ?? new double[6]) && Same(point.Mass?.Components() ?? new double[6])))
        {
            throw new InvalidDataException($"Point {point.Label} differs between X and Y and cannot be turned. Copy without assignments.");
        }
        return point;
    }
}
