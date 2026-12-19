using Structural.Application.Commands;
using Structural.Application.Queries;
using Structural.Core.Domain;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Structural.Hosts.Desktop;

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

    internal async Task ExerciseExchange(string file)
    {
        await Idle();
        var export = Structural.Application.Interop.E2k.E2kExporter.Export(session.Document);
        var copy = Structural.Application.Interop.E2k.E2kImporter.Import(export.Text.Split('\n'));
        if (copy.Model.Frames.Length != session.Document.Frames.Length) throw new InvalidOperationException("Exchange failed.");
        var report = ReportWindow("Export report", export.Report.ToString());
        report.Show();
        await Task.Delay(300);
        if (Keyboard.FocusedElement != report.Content) throw new InvalidOperationException("Report did not take focus.");
        UiTestHarness.CaptureWindow(report, file);
        report.Close();
    }

    /// <summary>Meshes the sample with bending shells, shows the report, solves it and captures the elements.</summary>
    internal async Task ExerciseMesh(string file)
    {
        await Idle();
        var shells = session.Document.Definitions.ShellSections.Select(s => new DefineShellSection(s with { Modeling = ShellModelingType.ShellThick }));
        if (await Submit([.. shells, new DefineMesh(new(0.75))]) is { } error) throw new InvalidOperationException(error);
        var report = ReportWindow("Mesh report", MeshSummary.Describe(session.Document));
        report.Show();
        await Task.Delay(300);
        UiTestHarness.CaptureWindow(report, Path.ChangeExtension(file, "Report.png"));
        report.Close();
        await RunAnalysis();
        var output = session.Output ?? throw new InvalidOperationException(Status.Text);
        if (output.Study.Model.Quads.IsDefaultOrEmpty) throw new InvalidOperationException("The mesh was not used.");
        var window = new BuildingWindow(output.Study, "Mesh preview") { Owner = this };
        window.Show();
        await window.Capture(Path.ChangeExtension(file, "Members.Wall.png"));
        window.Close();
    }

    /// <summary>Opens every registered form with all objects selected, walks the keyboard focus and captures it.</summary>
    internal async Task ExerciseForms(string file)
    {
        await Idle();
        viewport.Selection.Set(explorer.Rows.Select(r => r.Item.Id));
        var menus = MainMenu.Items.OfType<MenuItem>().ToArray();
        foreach (var form in FormRegistry.All.Concat(DefinitionFamilies.Every.Select(f => f.Editor(null, null))))
        {
            var parent = form.Menu.Length == 0 ? null : menus.Single(m => m.Header.ToString()!.Replace("_", "") == form.Menu.Split('/')[0]);
            foreach (var part in form.Menu.Split('/').Skip(1)) parent = parent!.Items.OfType<MenuItem>().Single(m => Equals(m.Header, part));
            if (parent != null && !parent.Items.OfType<MenuItem>().Any(m => Equals(m.Header, form.Title + "..."))) throw new InvalidOperationException(form.Id + " has no menu item.");
            var window = dialogs.Create(form);
            window.Show();
            window.Activate();
            await Task.Delay(120);
            var first = Keyboard.FocusedElement as FrameworkElement;
            if (first == null || !window.IsKeyboardFocusWithin) throw new InvalidOperationException(form.Id + " did not take focus.");
            var seen = new HashSet<object> { first };
            while (Keyboard.FocusedElement is FrameworkElement at && at.MoveFocus(new(FocusNavigationDirection.Next)) &&
                window.IsKeyboardFocusWithin && seen.Add(Keyboard.FocusedElement)) { }
            if (!seen.OfType<Button>().Any(b => b.IsCancel)) throw new InvalidOperationException(form.Id + " does not reach Close from the keyboard.");
            first.Focus();
            await Task.Delay(60);
            UiTestHarness.CaptureWindow(window, Path.ChangeExtension(file, form.Id + ".png"));
            window.Close();
        }
        viewport.ColorBy = Structural.Hosts.Viewport.ColorMode.Section;
        viewport.Selection.Set(session.Document.Frames.Take(2).Select(f => f.Id));
        await Task.Delay(100);
        UiTestHarness.CaptureWindow(this, Path.ChangeExtension(file, "View.png"));
        if (session.Document.Version != saved) throw new InvalidOperationException("Opening a form changed the model.");
    }

    internal async Task ExerciseBlank(string file)
    {
        await Idle();
        if (session.Document.Points.Length != 0 || !viewport.Camera.Plan || runButton.IsEnabled ||
            !DrawMode.Focus() || !DrawMode.MoveFocus(new(FocusNavigationDirection.Next)) || !ActiveLevel.IsKeyboardFocusWithin)
        {
            throw new InvalidOperationException("Blank startup or keyboard traversal failed.");
        }
        if (!drawingButtons[0].Focus() || !drawingButtons[0].MoveFocus(new(FocusNavigationDirection.Next)) ||
            !drawingButtons[1].IsKeyboardFocused)
        {
            throw new InvalidOperationException("Drawing toolbar keyboard traversal failed.");
        }
        foreach (int index in new[] { 0, 1, 4, 5, 2 })
        {
            drawingButtons[index].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (DrawMode.SelectedIndex != index) throw new InvalidOperationException("Incorrect drawing mode.");
        }
        var drawMenu = MainMenu.Items.OfType<MenuItem>().Single(i => i.Header.ToString() == "_Draw");
        if (!drawMenu.IsVisible || drawMenu.ActualHeight < 15 || drawMenu.ActualWidth < 20)
        {
            throw new InvalidOperationException("Draw menu is not visible.");
        }
        viewport.Focus();
        await Idle();
        UiTestHarness.CaptureWindow(this, file);
        var center = new Point(viewport.ActualWidth / 2, viewport.ActualHeight / 2);
        viewport.Pick(center);
        viewport.Pick(center + new Vector(144, 0));
        await Idle();
        if (session.Document.Frames.Length != 1 || session.Document.Points.Length != 2)
        {
            throw new InvalidOperationException(Status.Text);
        }
        Navigate(false);
        await Idle();
        if (!session.Document.Points.IsEmpty) throw new InvalidOperationException("Undo failed.");
        Navigate(true);
        await Idle();
        drawingButtons[3].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (DrawMode.SelectedIndex != 3) throw new InvalidOperationException("Column toolbar failed.");
        viewport.Pick(center);
        await Idle();
        if (session.Document.Frames.Length != 2 || session.Document.Points.Length != 3)
        {
            throw new InvalidOperationException(Status.Text);
        }
        drawingButtons[4].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        viewport.Pick(center);
        viewport.Pick(center + new Vector(144, -108));
        await Idle();
        drawingButtons[5].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        viewport.Pick(center);
        viewport.Pick(center + new Vector(144, 0));
        await Idle();
        drawingButtons[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        viewport.Pick(center + new Vector(72, -72));
        await Idle();
        if (session.Document.Areas.Length != 2 || session.Document.Points.Length != 7)
        {
            throw new InvalidOperationException("Plan object creation failed. " + Status.Text);
        }
        views[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle();
        if (viewport.Camera.Plan || viewport.FirstPick != null || viewport.PlanPick != null)
        {
            throw new InvalidOperationException("Drawing was not cancelled in 3D.");
        }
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
            var target = initial.Areas.First(a => !a.IsWall);
            explorer.Select(file.Contains("EditorSourcePoint") ? target.Corners.First() : target.Id);
            await Idle();
            if (!PropertyMode.IsVisible || !PropertyMode.Focus() ||
                !PropertyMode.MoveFocus(new(FocusNavigationDirection.Previous)) || Keyboard.FocusedElement is not TabItem properties ||
                !properties.MoveFocus(new(FocusNavigationDirection.Next)) || !PropertyMode.IsKeyboardFocusWithin)
                throw new InvalidOperationException($"Source inspector traversal failed. Visible {PropertyMode.IsVisible}, focus {Keyboard.FocusedElement}, {Status.Text}");
            PropertyMode.SelectedIndex = 1;
            if (Fields.IsEnabled) throw new InvalidOperationException("Prepared settings were editable.");
            PropertyMode.SelectedIndex = 0;
            if (!Fields.IsEnabled || Fields.Children.Count < 4) throw new InvalidOperationException("Missing source rows.");
            if (file.Contains("EditorSourcePoint") &&
                !Fields.Children.OfType<TextBlock>().Any(t => t.Text.StartsWith("Connected objects (", StringComparison.Ordinal)))
            {
                throw new InvalidOperationException("Missing physical point connectivity.");
            }
            PropertyMode.Focus();
            if (file.Contains("BeamInfo"))
            {
                ShowFrameInfo(initial.Frames.First(f => f.Label.StartsWith("B", StringComparison.Ordinal)).Id);
                return;
            }
            if (file.Contains("PlanLevel"))
            {
                Project(true);
                ExplorerTabs.SelectedIndex = 0;
                viewport.ShowDimensions = true;
                viewport.InvalidateVisual();
            }
            if (file.Contains("Explorer")) ExplorerTabs.SelectedIndex = 0;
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
        var byId = Rail.Children.OfType<Button>().Single(button => button.ContextMenu != null);
        var exactFrame = byId.ContextMenu.Items.OfType<MenuItem>().Single(i => (string)i.Header == "Frame...");
        exactFrame.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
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
        if (!session.Locked || !lockKey.IsVisible || Fields.IsEnabled || await Submit([new DeleteMember(initial.Frames[0].Id)]) == null)
        {
            throw new InvalidOperationException("Results did not lock the model.");
        }
        lockKey.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (session.Locked || session.Output == null) throw new InvalidOperationException("Unlock failed or lost the results.");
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
