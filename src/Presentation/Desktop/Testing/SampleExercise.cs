using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

/// <summary>Picks, draws, edits, undoes, solves, locks and unlocks the three-story sample with real controls.</summary>
internal sealed class SampleExercise(PhysicalEditor window, string file) : EditorExercise(window, file)
{
    public override async Task Run()
    {
        await Idle();
        var initial = Model;
        await PickAfterResize(initial.Points.Last());
        await DrawBetweenJoints();
        await EditFrame(initial);
        await Solve(initial);
        if (File.Contains("Gravity"))
        {
            Editor.Analysis.Selected = "Gravity";
            await Editor.Analysis.Run();
            var output = Editor.Document.Session.Output ?? throw new InvalidOperationException(Status);
            var results = new BuildingWindow(output.Study, "Gravity preview") { Owner = Window };
            results.Show();
            await results.Capture(File);
            results.Close();
            return;
        }
        if (initial.Areas.Length > 0) await EditShell(initial);
        Editor.Choose(initial.Frames.Last().Id);
        if (File.Contains("Tree")) Editor.Explorer.Reveal("Frame sections");
        await Idle();
        Capture();
    }

    private async Task PickAfterResize(PointObject point)
    {
        var viewport = Window.Viewport;
        Window.Project(true);
        Window.Project(false);
        viewport.Camera.Drag(new Vector(8, 3), false);
        viewport.Camera.Drag(new Vector(15, 1), true);
        viewport.Camera.Wheel(120);
        Window.Width -= 80;
        viewport.InvalidateVisual();
        await Idle();
        viewport.Pick(viewport.Camera.Project(Model, viewport.RenderSize)[point.Id]);
        Require(Editor.Selection.Current?.Id == point.Id && (Window.Objects.SelectedItem as ModelRow)?.Item.Id == point.Id, "Point picking failed after camera and size changes.");
        Window.Width += 80;
        Window.Project(false);
        await Idle();
    }

    private async Task DrawBetweenJoints()
    {
        var viewport = Window.Viewport;
        var pencil = Window.Rail.Children.OfType<Button>().Single(b => b.ContextMenu != null);
        var exact = pencil.ContextMenu.Items.OfType<MenuItem>().Single(i => (string)i.Header == "Frame...");
        await Press(exact.Command, Idle);
        var corners = Model.Points.Where(p => p.Story.Value == "Base").OrderBy(p => p.Label).ToArray();
        var projected = viewport.Camera.Project(Model, viewport.RenderSize);
        viewport.Pick(projected[corners[0].Id]);
        viewport.Pick(projected[corners[2].Id]);
        Require(viewport.Draft.Count == 2, "The view does not show the picked joints.");
        Require(!Control<Button>("Property.Apply").IsEnabled, "A member without a label can be drawn.");
        Control<TextBox>("Label").Text = "D99";
        await Idle();
        Click(Control<Button>("Property.Apply"));
        await Idle();
        Require(Model.Frames.Last().Label == "D99" && Model.Frames.Last().J == corners[2].Id, "Drawing by picking failed: " + Status);
        Require(Editor.Selection.Current?.Id == Model.Frames.Last().Id, "The new frame is not selected.");
        await Press(Editor.Document.UndoCommand, Idle);
    }

    private async Task EditFrame(PhysicalModel initial)
    {
        var frame = initial.Frames.First();
        Editor.Choose(frame.Id);
        await Idle();
        Editor.Units.Current = UnitDisplayService.Sets.Single(s => s.Title == "N, m");
        // The last field reaches Apply by keyboard once there is something to apply.
        var last = Control<TextBox>("Shear As3");
        Require(last.Focus() && last.MoveFocus(new(FocusNavigationDirection.Next)) && Keyboard.FocusedElement is Button &&
            ((Button)Keyboard.FocusedElement).MoveFocus(new(FocusNavigationDirection.Previous)) && last.IsKeyboardFocused, "Editor keyboard traversal failed.");
        async Task Apply()
        {
            Click(Control<Button>("Property.Apply"));
            await Idle();
        }
        Control<TextBox>("P at I").Text = "0";
        Control<TextBox>("P at J").Text = "0";
        await Apply();
        Require(!Editor.Document.IsDirty && Status.Contains("MS1501"), "Unstable releases were not rejected: " + Status);
        Require(((FramePropertiesViewModel)Editor.Properties.Content!).Failed, "The panel does not show the error.");
        Control<TextBox>("P at I").Text = "";
        Control<TextBox>("P at J").Text = "";
        Control<TextBox>("M2 at J").Text = "3000";
        Require(!Control<TextBox>("Number of stations").IsEnabled, "The automatic number of stations can be typed.");
        Control<ComboBox>("Output stations").SelectedIndex = 1;
        Control<TextBox>("Number of stations").Text = "5";
        var factor = Control<TextBox>("Bending I33");
        factor.Text = "-1";
        Require(!Control<Button>("Property.Apply").IsEnabled, "A negative factor can be applied.");
        factor.Text = 0.8.ToString(System.Globalization.CultureInfo.CurrentCulture);
        await Idle();
        await Apply();
        Require(Model.Frames.First().Factors?.Iz == 0.8 && Model.Frames.First().Assignments is { Stations.Count: 5, Releases.J.M2: 3000 }, "Modifier edit failed: " + Status);
        await Press(Editor.Document.UndoCommand, Idle);
        await Press(Editor.Document.RedoCommand, Idle);
        await Press(Editor.Document.UndoCommand, Idle);
    }

    private async Task Solve(PhysicalModel initial)
    {
        await Editor.Analysis.Run();
        await Idle();
        var session = Editor.Document.Session;
        Require(!Editor.Document.IsDirty && session.Output?.Version == initial.Version, "Editor solve or history failed: " + Status);
        var unlock = Window.AnalysisTools.Children.OfType<Button>().Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Unlock");
        Require(session.Locked && unlock.IsVisible && !Control<ComboBox>("Output stations").IsEnabled &&
            await Editor.Document.Submit([new DeleteMember(initial.Frames[0].Id)]) != null, "Results did not lock the model.");
        Click(unlock);
        Require(!session.Locked && session.Output != null && !unlock.IsVisible, "Unlock failed or lost the results.");
    }

    private async Task EditShell(PhysicalModel initial)
    {
        Editor.Choose(initial.Areas[0].Id);
        await Idle();
        Control<ComboBox>("Behavior").SelectedIndex = 3;
        Click(Control<Button>("Property.Apply"));
        await Idle();
        Require(Model.Areas[0].Section.Value.EndsWith("-ShellThick", StringComparison.Ordinal), "Shell assignment failed: " + Status);
        if (File.Contains("Shell")) Capture();
        await Press(Editor.Document.UndoCommand, Idle);
        await Editor.Analysis.Run();
    }
}
