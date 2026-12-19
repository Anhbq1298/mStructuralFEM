using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using System.Windows;
using System.Windows.Media;

namespace Structural.Hosts.Desktop;

/// <summary>One short link for each restrained axis. X is red, Y green and Z blue.</summary>
internal sealed class SupportPreview : FrameworkElement
{
    public static readonly DependencyProperty RestraintsProperty = DependencyProperty.Register(nameof(Restraints), typeof(Restraint),
        typeof(SupportPreview), new FrameworkPropertyMetadata(Restraint.Free, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Vector[] Ways = [new(-0.87, 0.42), new(0.87, 0.42), new(0, 1)];

    public Restraint Restraints
    {
        get => (Restraint)GetValue(RestraintsProperty);
        set => SetValue(RestraintsProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = (Brush)(TryFindResource("Ink") ?? Brushes.Gray);
        var centre = new Point(ActualWidth / 2, ActualHeight * 0.38);
        SupportSymbol.Draw(dc, centre, Restraints, Ways, 10, Math.Min(ActualWidth, ActualHeight) * 0.42, ink, 5);
        dc.DrawEllipse(ink, null, centre, 3, 3);
    }
}
