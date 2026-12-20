using System.Windows;

namespace Architecture;

/// <summary>Breaks the rule on purpose in a base class. The lambda captures a value, so the compiler puts it in a nested class.</summary>
internal abstract class LeakyViewModelBase
{
    public static Func<FrameworkElement> View(double width) => () => new SampleView { Width = width };
}
