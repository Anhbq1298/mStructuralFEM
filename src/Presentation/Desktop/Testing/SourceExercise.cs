using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

/// <summary>Reads a prepared model that nobody may edit. Runs only with a private file given by MSTRUCT_STUDY.</summary>
internal sealed class SourceExercise(PhysicalEditor window, string file) : EditorExercise(window, file)
{
    public override async Task Run()
    {
        await Idle();
        var viewport = Window.Viewport;
        Window.Project(true);
        Window.Project(false);
        viewport.Camera.Drag(new Vector(5, 1), false);
        viewport.Camera.Drag(new Vector(2, 2), true);
        viewport.Camera.Wheel(120);
        Window.Width -= 40;
        await Idle();
        var last = Model.Points.Last();
        Editor.Choose(last.Id);
        await Idle();
        viewport.Pick(viewport.Camera.Project(Model, viewport.RenderSize)[last.Id]);
        Require(Editor.Selection.Current?.Id == last.Id, "Dense point selection failed.");
        Window.Width += 40;
        Window.Project(false);
        var target = Model.Areas.First(a => !a.IsWall);
        Editor.Choose(File.Contains("EditorSourcePoint") ? target.Corners.First() : target.Id);
        await Idle();
        var mode = Window.PropertyMode;
        Require(mode.IsVisible && mode.Focus() && mode.MoveFocus(new(FocusNavigationDirection.Previous)) && Keyboard.FocusedElement is TabItem, "Source inspector traversal failed. " + Status);
        Editor.Properties.ModeIndex = 1;
        Require(Editor.Properties.Content is PropertyFormViewModel { IsEditable: false }, "Prepared settings were editable.");
        Editor.Properties.ModeIndex = 0;
        Require(Editor.Properties.Content is SourceProperties { Groups.Count: > 1 }, "Missing source rows.");
        if (File.Contains("EditorSourcePoint"))
        {
            Require(((SourceProperties)Editor.Properties.Content!).Groups.Any(g => g.Title.StartsWith("Connected objects (", StringComparison.Ordinal)), "Missing physical point connectivity.");
        }
        if (File.Contains("BeamInfo"))
        {
            Editor.Inspect(Model.Frames.First(f => f.Label.StartsWith('B')).Id);
            return;
        }
        if (File.Contains("PlanLevel"))
        {
            Window.Project(true);
            viewport.ShowDimensions = true;
            viewport.InvalidateVisual();
        }
        if (File.Contains("Explorer") || File.Contains("PlanLevel")) Editor.Explorer.Open(ExplorerTab.Model);
        await Idle();
        Capture();
    }
}
