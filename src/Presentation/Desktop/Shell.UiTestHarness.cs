using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Structural.Hosts.Desktop;

public sealed partial class Shell
{
    private bool RunHarness()
    {
        if (UiTestHarness.FileName is not { } file)
        {
            return false;
        }
        if (file.Contains("Editor"))
        {
            OpenPhysical(file.Contains("EditorSource") ? "SourceCapture" : "Demo");
        }
        else if (file.Contains("Building"))
        {
            OpenBuilding(file.Contains("Mass"), true, file);
        }
        else
        {
            Capture(file);
        }
        return true;
    }

    private void AttachHarness(PhysicalEditor editor)
    {
        if (UiTestHarness.FileName is { } file)
        {
            editor.Loaded += async (_, _) =>
            {
                try
                {
                    await (file.Contains("Exchange") ? editor.ExerciseExchange(file) : file.Contains("Forms") ? editor.ExerciseForms(file) : file.Contains("Mesh") ? editor.ExerciseMesh(file) : editor.Exercise(file));
                    editor.Close();
                    Close();
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex);
                    System.Windows.Application.Current.Shutdown(1);
                }
            };
        }
    }

    async void Capture(string file)
    {
        await Task.Delay(700);
        Projection(true);
        Select(work.Model.Bars[0]);
        await Task.Delay(120);
        var modulus = fields.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<TextBox>()).Last();
        modulus.Text = "180000000000";
        fields.Children.OfType<System.Windows.Controls.Button>().Single().RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (work.Model.Bars[0].E != 180e9)
        {
            throw new InvalidOperationException("Bar edit failed.");
        }
        Edit(work.Undo);
        Projection(false);
        Select(work.Model.Joints[^1]);
        await Dispatcher.InvokeAsync(() => fields.UpdateLayout(), System.Windows.Threading.DispatcherPriority.Loaded);
        var input = fields.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<TextBox>()).Last();
        var apply = fields.Children.OfType<System.Windows.Controls.Button>().Single();
        if (!input.Focus() || !input.MoveFocus(new(FocusNavigationDirection.Next)) || !apply.IsKeyboardFocused
            || !apply.MoveFocus(new(FocusNavigationDirection.Previous)) || !input.IsKeyboardFocused)
        {
            throw new InvalidOperationException("Keyboard traversal between Fz and Apply failed.");
        }
        input.Text = "-60000";
        apply.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (work.Model.Joints[^1].Fz != -60000)
            throw new InvalidOperationException("Apply failed");
        Edit(work.Undo);
        if (work.Model.Joints[^1].Fz != -120000)
            throw new InvalidOperationException("Undo failed");
        await work.Run(default);
        ShowResult();
        await Task.Delay(500);
        UiTestHarness.CaptureWindow(this, file);
        Close();
    }

}
