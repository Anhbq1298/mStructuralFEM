using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Structural.Hosts.Desktop;

internal static class UiTestHarness
{
    internal static string? FileName { get; } = Environment.GetEnvironmentVariable("MSTRUCT_CAPTURE");
    internal static bool Active => FileName != null;
    internal static bool Dark => FileName?.Contains("Dark") == true;
    internal static string? StudyPath => Environment.GetEnvironmentVariable("MSTRUCT_STUDY");

    internal static void CaptureWindow(Window window, string file)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(window.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(file);
        encoder.Save(stream);
    }
}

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
                    await editor.Exercise(file);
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

public sealed partial class BuildingWindow
{
    public async Task Capture(string file)
    {
        await Task.Delay(350);
        if (study.Result.Modes.Length > 1)
        {
            modes.Focus();
            modes.SelectedIndex = 1;
            await Task.Delay(150);
            modes.SelectedIndex = 0;
            await Task.Delay(250);
        }
        if (file.Contains("Members"))
        {
            memberTab.IsSelected = true;
            await Task.Delay(180);
            groups.Focus();
            groups.SelectedIndex = 2;
            await Task.Delay(120);
            groups.SelectedIndex = file.Contains("Wall") ? 7 : file.Contains("Floor") ? 6 : 0;
            groups.ScrollIntoView(groups.SelectedItem);
            await Task.Delay(300);
        }
        UiTestHarness.CaptureWindow(this, file);
    }

}

public sealed partial class PhysicalEditor
{
    private async Task Idle()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        while (operation != null)
        {
            await Task.Delay(40, timeout.Token);
        }
        await Task.Delay(150, timeout.Token);
    }

    internal async Task Exercise(string file)
    {
        await Idle();
        var initial = session.Document;
        if (file.Contains("EditorSource"))
        {
            Project(true);
            Project(false);
            viewport.Camera.Drag(new Vector(5, 1), false);
            viewport.Camera.Drag(new Vector(2, 2), true);
            viewport.Camera.Wheel(120);
            Width -= 40;
            await Idle();
            var lastPoint = initial.Points.Last();
            explorer.Select(lastPoint.Id);
            await Idle();
            viewport.Pick(viewport.Camera.Project(initial, viewport.RenderSize)[lastPoint.Id]);
            if (selection?.Id != lastPoint.Id) throw new InvalidOperationException("Dense point selection failed.");
            Width += 40;
            Project(false);
            var target = initial.Areas.OfType<Structural.Core.Domain.FloorObject>().First();
            explorer.Select(target.Id);
            await Idle();
            if (!PropertyMode.IsVisible || !PropertyMode.Focus() ||
                !PropertyMode.MoveFocus(new(FocusNavigationDirection.Previous)) || !viewport.IsKeyboardFocused ||
                !viewport.MoveFocus(new(FocusNavigationDirection.Next)) || !PropertyMode.IsKeyboardFocusWithin)
                throw new InvalidOperationException($"Source inspector traversal failed. Visible {PropertyMode.IsVisible}, focus {Keyboard.FocusedElement}, {Status.Text}");
            PropertyMode.SelectedIndex = 1;
            if (Fields.IsEnabled) throw new InvalidOperationException("Prepared settings were editable.");
            PropertyMode.SelectedIndex = 0;
            if (!Fields.IsEnabled || Fields.Children.Count < 4) throw new InvalidOperationException("Missing source rows.");
            PropertyMode.Focus();
            await Idle();
            UiTestHarness.CaptureWindow(this, file);
            return;
        }
        var frame = initial.Frames.First();
        var point = initial.Points.Last();
        Project(true);
        Project(false);
        viewport.Camera.Drag(new Vector(8, 3), false);
        viewport.Camera.Drag(new Vector(15, 1), true);
        viewport.Camera.Wheel(120);
        Width -= 80;
        viewport.InvalidateVisual();
        await Idle();
        var projected = viewport.Camera.Project(initial, viewport.RenderSize);
        viewport.Pick(projected[point.Id]);
        if (selection?.Id != point.Id)
        {
            throw new InvalidOperationException("Point picking failed after camera and size changes.");
        }
        Width += 80;
        Project(false);
        await Idle();
        BeginDraw("Frame");
        var corners = initial.Points.Where(p => p.Story.Value == "Base").OrderBy(p => p.Label).ToArray();
        projected = viewport.Camera.Project(initial, viewport.RenderSize);
        viewport.Pick(projected[corners.First().Id]);
        viewport.Pick(projected[corners[2].Id]);
        Fields.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<TextBox>()).Single().Text = "D99";
        Fields.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle();
        if (session.Document.Frames.Last().Label != "D99" || session.Document.Frames.Last().J != corners[2].Id)
        {
            throw new InvalidOperationException("Drawing by picking failed: " + Status.Text);
        }
        Navigate(false);
        await Idle();
        explorer.Select(frame.Id);
        await Idle();
        TextBox Field(string key) => Fields.Children.OfType<DockPanel>()
            .SelectMany(row => row.Children.OfType<TextBox>())
            .Single(control => AutomationProperties.GetAutomationId(control) == "Property." + key);
        var last = Field("Iz");
        var apply = Fields.Children.OfType<Button>().Single();
        if (!last.Focus() || !last.MoveFocus(new(FocusNavigationDirection.Next)) || !apply.IsKeyboardFocused ||
            !apply.MoveFocus(new(FocusNavigationDirection.Previous)) || !last.IsKeyboardFocused)
        {
            throw new InvalidOperationException("Editor keyboard traversal failed.");
        }
        Field("IP").Text = "0";
        Field("JP").Text = "0";
        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle();
        if (Dirty || !Status.Text.Contains("MS1501"))
        {
            throw new InvalidOperationException("Unstable releases were not rejected: " + Status.Text);
        }
        Field("IP").Text = "Fixed";
        Field("JP").Text = "Fixed";
        Field("JM2").Text = "3000";
        Field("Stations").Text = "5";
        last.Text = "-1";
        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle();
        if (Dirty || !Status.Text.Contains("MS1202"))
        {
            throw new InvalidOperationException("Invalid edit was not rejected: " + Status.Text);
        }
        last.Text = 0.8.ToString(System.Globalization.CultureInfo.CurrentCulture);
        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle();
        if (session.Document.Frames.First().Factors?.Iz != 0.8 ||
            session.Document.Frames.First().Assignments is not { Stations.Count: 5, Releases.J.M2: 3000 })
        {
            throw new InvalidOperationException("Modifier edit failed: " + Status.Text);
        }
        Navigate(false);
        await Idle();
        Navigate(true);
        await Idle();
        Navigate(false);
        await Idle();
        await RunAnalysis();
        if (Dirty || session.Output?.Version != initial.Version)
        {
            throw new InvalidOperationException("Editor solve or history failed: " + Status.Text);
        }
        if (file.Contains("Gravity"))
        {
            analysis.SelectedIndex = 0;
            await RunAnalysis();
            var output = session.Output ?? throw new InvalidOperationException(Status.Text);
            var window = new BuildingWindow(output.Study, "Gravity preview") { Owner = this };
            window.Show();
            await window.Capture(file);
            window.Close();
            return;
        }
        if (initial.Areas.Length > 0)
        {
            explorer.Select(initial.Areas[0].Id);
            await Idle();
            var behavior = Fields.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<ComboBox>())
                .Single(box => AutomationProperties.GetAutomationId(box) == "Property.Modeling");
            behavior.SelectedIndex = 3;
            Fields.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Idle();
            if (!session.Document.Areas[0].Section.Value.EndsWith("-ShellThick", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Shell assignment failed: " + Status.Text);
            }
            if (file.Contains("Shell"))
            {
                Objects.Focus();
                await Idle();
                UiTestHarness.CaptureWindow(this, file);
                return;
            }
            Navigate(false);
            await Idle();
            await RunAnalysis();
        }
        explorer.Select(initial.Frames.Last().Id);
        Objects.Focus();
        await Idle();
        UiTestHarness.CaptureWindow(this, file);
    }
}
