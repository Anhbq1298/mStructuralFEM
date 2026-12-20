using Structural.Core.Domain;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Structural.Hosts.Desktop;

/// <summary>Steps shared by the exercises that drive a real editor window.</summary>
internal abstract class EditorExercise(PhysicalEditor window, string file)
{
    protected PhysicalEditor Window { get; } = window;
    protected string File { get; } = file;
    protected EditorViewModel Editor => Window.Editor;
    protected PhysicalModel Model => Editor.Document.Model;
    protected string Status => Editor.Operation.Status;

    public abstract Task Run();

    protected async Task Idle()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        while (Editor.Operation.IsBusy) await Task.Delay(40, timeout.Token);
        await Task.Delay(150, timeout.Token);
    }

    protected static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    protected static void Click(ButtonBase button)
    {
        if (!button.IsEnabled) throw new InvalidOperationException($"{AutomationProperties.GetName(button)} is disabled.");
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        // A raised click does not run the command, so it runs here in the same way as a real one.
        if (button.Command is { } command && command.CanExecute(button.CommandParameter)) command.Execute(button.CommandParameter);
    }

    protected static async Task Press(ICommand command, Func<Task> idle)
    {
        Require(command.CanExecute(null), "A command is disabled.");
        command.Execute(null);
        await idle();
    }

    /// <summary>A control in the property panel by its accessible name.</summary>
    protected T Control<T>(string name) where T : FrameworkElement => Children(Window.PropertyPane).OfType<T>()
        .Single(c => c.IsVisible && (AutomationProperties.GetName(c) == name || AutomationProperties.GetAutomationId(c) == name));

    protected static IEnumerable<DependencyObject> Children(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var next in Children(child)) yield return next;
        }
    }

    protected void Capture(string? path = null) => UiTestHarness.CaptureWindow(Window, path ?? File);
}
