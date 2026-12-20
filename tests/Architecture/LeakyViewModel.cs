using System.Windows;

namespace Architecture;

/// <summary>Breaks the rule on purpose: it makes a view inside a lambda.</summary>
internal sealed class LeakyViewModel
{
    public Func<FrameworkElement> View { get; } = () => new SampleView();
}
