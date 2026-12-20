using Structural.Core.Domain;

namespace Verification;

/// <summary>Independent resultant of the assigned object loads: force and moment about the origin by 4-point Gauss integration in global axes.</summary>
internal static class LoadResultant
{
    public static (V3 Force, V3 Moment) Of(PhysicalModel m)
    {
        var p = m.Points.ToDictionary(x => x.Id, x => x.Position);
        var force = new V3(0, 0, 0);
        var moment = new V3(0, 0, 0);
        void Add(V3 f, V3 at)
        {
            force += f;
            moment += at.Cross(f);
        }
        double[] x = [0.06943184420297371, 0.33000947820757187, 0.6699905217924281, 0.9305681557970262];
        double[] w = [0.17392742256872692, 0.3260725774312731, 0.3260725774312731, 0.17392742256872692];
        foreach (var l in m.Loads!.PointForces)
        {
            Add(l.Force, p[l.Target]);
            moment += l.Moment;
        }
        V3 Axis(FrameObject f, LoadDirection d)
        {
            var one = (p[f.J] - p[f.I]).Unit();
            bool column = Math.Abs(one.Z) > 0.999;
            var up = column ? new V3(1, 0, 0) : new V3(0, 0, 1);
            var two = (up - one * up.Dot(one)).Unit();
            var three = one.Cross(two);
            double a = f.Factors?.Angle ?? 0;
            return d switch
            {
                LoadDirection.GlobalX => new(1, 0, 0),
                LoadDirection.GlobalY => new(0, 1, 0),
                LoadDirection.GlobalZ => new(0, 0, 1),
                LoadDirection.Gravity => new(0, 0, -1),
                LoadDirection.Local1 => one,
                LoadDirection.Local2 => two * Math.Cos(a) + three * Math.Sin(a),
                _ => three * Math.Cos(a) - two * Math.Sin(a)
            };
        }
        foreach (var l in m.Loads.FrameConcentrated)
        {
            var f = m.Frames.Single(z => z.Id == l.Target);
            var v = Axis(f, l.Direction) * l.Value;
            if (l.Moment) moment += v;
            else Add(v, p[f.I] + (p[f.J] - p[f.I]) * l.Position);
        }
        foreach (var l in m.Loads.FrameDistributed)
        {
            var f = m.Frames.Single(z => z.Id == l.Target);
            var span = p[f.J] - p[f.I];
            for (int i = 0; i < 4; i++)
            {
                double s = l.From + (l.To - l.From) * x[i];
                var v = Axis(f, l.Direction) * ((l.Start + (l.End - l.Start) * x[i]) * w[i] * (l.To - l.From) * span.Length());
                if (l.Moment) moment += v;
                else Add(v, p[f.I] + span * s);
            }
        }
        foreach (var l in m.Loads.AreaUniform)
        {
            var a = m.Areas.Single(z => z.Id == l.Target);
            var c = a.Corners.Select(id => p[id]).ToArray();
            for (int i = 2; i < c.Length; i++)
            {
                var n = (c[i - 1] - c[0]).Cross(c[i] - c[0]);
                var direction = l.Direction switch
                {
                    LoadDirection.Gravity => new V3(0, 0, -1),
                    LoadDirection.GlobalX => new V3(1, 0, 0),
                    LoadDirection.GlobalY => new V3(0, 1, 0),
                    _ => n.Unit()
                };
                Add(direction * (l.Value * n.Length() / 2), (c[0] + c[i - 1] + c[i]) * (1d / 3));
            }
        }
        return (force, moment);
    }
}
