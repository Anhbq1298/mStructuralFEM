using Structural.Core.Domain;
using System.Windows;
using System.Windows.Media;

namespace Structural.Hosts.Desktop;

/// <summary>One short link for each restrained axis. X is red, Y green and Z blue.</summary>
internal sealed class SupportPreview : FrameworkElement
{
    public static readonly DependencyProperty RestraintsProperty = DependencyProperty.Register(nameof(Restraints), typeof(Restraint),
        typeof(SupportPreview), new FrameworkPropertyMetadata(Restraint.Free, FrameworkPropertyMetadataOptions.AffectsRender));

    // The links lie on the negative side of each axis.
    private static readonly (Restraint Move, Restraint Turn, Vector Way, Color Ink)[] Axes =
    [
        (Restraint.U1, Restraint.R1, new(-0.87, 0.42), Color.FromRgb(0xD9, 0x4B, 0x4B)),
        (Restraint.U2, Restraint.R2, new(0.87, 0.42), Color.FromRgb(0x2E, 0x9E, 0x5B)),
        (Restraint.U3, Restraint.R3, new(0, 1), Color.FromRgb(0x3B, 0x7D, 0xD8))
    ];

    public Restraint Restraints
    {
        get => (Restraint)GetValue(RestraintsProperty);
        set => SetValue(RestraintsProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = (Brush)(TryFindResource("Ink") ?? Brushes.Gray);
        var centre = new Point(ActualWidth / 2, ActualHeight * 0.38);
        double reach = Math.Min(ActualWidth, ActualHeight) * 0.42;
        var ends = new List<Point>();
        foreach (var (move, turn, way, color) in Axes)
        {
            bool moves = Restraints.HasFlag(move);
            bool turns = Restraints.HasFlag(turn);
            if (!moves && !turns) continue;
            var pen = new Pen(new SolidColorBrush(color), 1.6);
            var a = centre + way * 10;
            var b = centre + way * reach;
            dc.DrawLine(pen, a, b);
            ends.Add(b);
            foreach (var mark in new[] { a, b }) Mark(dc, pen, mark, way, moves, turns);
        }
        var light = new Pen(ink, 0.6) { DashStyle = DashStyles.Dot };
        for (int i = 0; i < ends.Count && ends.Count > 1; i++) dc.DrawLine(light, ends[i], ends[(i + 1) % ends.Count]);
        dc.DrawEllipse(ink, null, centre, 3, 3);
    }

    // A pin holds movement, two ticks hold movement and rotation, an asterisk holds rotation.
    private static void Mark(DrawingContext dc, Pen pen, Point at, Vector way, bool moves, bool turns)
    {
        if (moves && !turns)
        {
            dc.DrawEllipse(pen.Brush, null, at, 2.6, 2.6);
            return;
        }
        var across = new Vector(-way.Y, way.X);
        if (moves)
        {
            foreach (double shift in new[] { -3d, 3d }) dc.DrawLine(pen, at + way * shift - across * 5, at + way * shift + across * 5);
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            var (sin, cos) = Math.SinCos(i * Math.PI / 3);
            dc.DrawLine(pen, at - new Vector(cos, sin) * 4, at + new Vector(cos, sin) * 4);
        }
    }
}
