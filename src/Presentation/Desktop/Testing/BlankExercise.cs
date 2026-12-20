using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

/// <summary>Draws each kind of object on a blank model with the toolbar and clicks in the plan.</summary>
internal sealed class BlankExercise(PhysicalEditor window, string file) : EditorExercise(window, file)
{
    public override async Task Run()
    {
        await Idle();
        var viewport = Window.Viewport;
        var tools = Window.DrawingButtons;
        Require(Math.Abs(Window.DrawMode.ActualHeight - 28) < 0.01, "Expected a 28 DIP drawing input.");
        double initial = viewport.ActualWidth;
        Window.DockExplorer(true);
        Window.UpdateLayout();
        Require(Grid.GetColumn(Window.ExplorerPane) == 3 && viewport.ActualWidth == initial, "Docking changed the viewport width.");
        Window.ShowExplorer(false);
        Window.UpdateLayout();
        Require(viewport.ActualWidth > initial, "Collapsing the explorer did not release space.");
        Window.ShowExplorer(true);
        Window.DockExplorer(false);
        Window.UpdateLayout();
        Require(viewport.ActualWidth == initial, "Explorer width was lost.");
        ThemePreference.Change("System");
        Require(ThemePreference.Mode == "System", "System mode was not retained.");
        ThemePreference.Change(UiTestHarness.Dark ? "Light" : "Dark");
        Require(viewport.Dark != UiTestHarness.Dark, "The live viewport did not follow the palette.");
        ThemePreference.Change(UiTestHarness.Dark ? "Dark" : "Light");
        Require(viewport.Dark == UiTestHarness.Dark, "The viewport did not restore its palette.");
        Require(Model.Points.IsEmpty && viewport.Camera.Plan && !Editor.Analysis.RunCommand.CanExecute(null) && Window.DrawMode.Focus() &&
            Window.DrawMode.MoveFocus(new(FocusNavigationDirection.Next)) && Window.ActiveLevel.IsKeyboardFocusWithin, "Blank startup or keyboard traversal failed.");
        Require(tools[0].Focus() && tools[0].MoveFocus(new(FocusNavigationDirection.Next)) && tools[1].IsKeyboardFocused, "Drawing toolbar keyboard traversal failed.");
        foreach (int index in new[] { 0, 1, 4, 5, 2 })
        {
            Click(tools[index]);
            Require(Editor.Drawing.ToolIndex == index && Window.DrawMode.SelectedIndex == index, "Incorrect drawing mode.");
        }
        var draw = Window.MainMenu.Items.OfType<MenuItem>().Single(i => i.Header.ToString() == "_Draw");
        Require(draw.IsVisible && draw.ActualHeight >= 15 && draw.ActualWidth >= 20, "Draw menu is not visible.");
        viewport.Focus();
        await Idle();
        Capture();
        var center = new Point(viewport.ActualWidth / 2, viewport.ActualHeight / 2);
        async Task Draw(int? tool, params Vector[] clicks)
        {
            if (tool is { } index) Click(tools[index]);
            foreach (var click in clicks) viewport.Pick(center + click);
            await Idle();
        }
        await Draw(null, default, new(144, 0));
        Require(Model.Frames.Length == 1 && Model.Points.Length == 2, Status);
        await Press(Editor.Document.UndoCommand, Idle);
        Require(Model.Points.IsEmpty, "Undo failed.");
        await Press(Editor.Document.RedoCommand, Idle);
        await Draw(3, default(Vector));
        Require(Model.Frames.Length == 2 && Model.Points.Length == 3, Status);
        await Draw(4, default, new(144, -108));
        await Draw(5, default, new(144, 0));
        await Draw(1, new Vector(72, -72));
        Require(Model.Areas.Length == 2 && Model.Points.Length == 7, "Plan object creation failed. " + Status);
        Require(Editor.Document.IsDirty && Window.Title.EndsWith('*'), "The title does not show unsaved changes.");
        Click(Window.ViewButtons[1]);
        await Idle();
        Require(!viewport.Camera.Plan && viewport.FirstPick == null && viewport.PlanPick == null, "Drawing was not cancelled in 3D.");
    }
}
