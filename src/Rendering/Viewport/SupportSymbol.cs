using Structural.Core.Domain;
using System.Windows;
using System.Windows.Media;

namespace Structural.Hosts.Viewport;

/// <summary>One short link for each restrained axis, on its negative side. X is red, Y green and Z blue.</summary>
public static class SupportSymbol
{
    private static readonly (Restraint Move, Restraint Turn, Pen Pen)[] Axes =
    [
        (Restraint.U1, Restraint.R1, Ink(0xD9, 0x4B, 0x4B)), (Restraint.U2, Restraint.R2, Ink(0x2E, 0x9E, 0x5B)), (Restraint.U3, Restraint.R3, Ink(0x3B, 0x7D, 0xD8))
    ];

    private static Pen Ink(byte r, byte g, byte b)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(r, g, b)), 1.3);
        pen.Freeze();
        return pen;
    }

    /// <summary>Ways are the screen directions of negative X, Y and Z.</summary>
    public static void Draw(DrawingContext dc, Point centre, Restraint restraints, IReadOnlyList<Vector> ways, double start, double end, Brush ink, double mark)
    {
        var ends = new List<Point>();
        for (int i = 0; i < 3; i++)
        {
            var (move, turn, pen) = Axes[i];
            bool moves = restraints.HasFlag(move);
            bool turns = restraints.HasFlag(turn);
            if (!moves && !turns) continue;
            var a = centre + ways[i] * start;
            var b = centre + ways[i] * end;
            dc.DrawLine(pen, a, b);
            ends.Add(b);
            Mark(dc, pen, b, ways[i], moves, turns, mark);
            if (start > mark * 2) Mark(dc, pen, a, ways[i], moves, turns, mark);
        }
        if (ends.Count < 2) return;
        var light = new Pen(ink, 0.5) { DashStyle = DashStyles.Dot };
        for (int i = 0; i < ends.Count; i++) dc.DrawLine(light, ends[i], ends[(i + 1) % ends.Count]);
    }

    // A pin holds movement, two ticks hold movement and rotation, an asterisk holds rotation.
    private static void Mark(DrawingContext dc, Pen pen, Point at, Vector way, bool moves, bool turns, double size)
    {
        if (moves && !turns)
        {
            dc.DrawEllipse(pen.Brush, null, at, size * 0.55, size * 0.55);
            return;
        }
        if (moves)
        {
            var across = new Vector(-way.Y, way.X) * size;
            foreach (double shift in new[] { -0.6, 0.6 }) dc.DrawLine(pen, at + way * (shift * size) - across, at + way * (shift * size) + across);
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            var (sin, cos) = Math.SinCos(i * Math.PI / 3);
            dc.DrawLine(pen, at - new Vector(cos, sin) * (size * 0.8), at + new Vector(cos, sin) * (size * 0.8));
        }
    }
}
