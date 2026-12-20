using Structural.Application.Commands;
using Structural.Core.Domain;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

/// <summary>Runs all cases of the sample and reads its tables in a real window.</summary>
internal sealed class TablesExercise(PhysicalEditor window, string file) : EditorExercise(window, file)
{
    public override async Task Run()
    {
        await Idle();
        var dead = Model.Definitions.LoadPatterns[0].Id;
        LoadPatternId push = new("PUSH");
        var roof = Model.Points.MaxBy(p => p.Position.Z)!.Id;
        Require(await Editor.Document.Submit([
            new DefineLoadPattern(new(push, LoadPatternType.Wind, 0)),
            new AssignPointForce([roof], push, LoadEditMode.Replace, new(20000, 0, 0), default),
            new DefineLoadCase(new("DEAD", new(), [new PatternCaseLoad(dead, 1)], new LinearStaticOptions())),
            new DefineLoadCase(new("WIND", new(), [new PatternCaseLoad(push, 1)], new LinearStaticOptions())),
            new DefineLoadCase(new("MODAL", new(), [], new ModalOptions(6))),
            new DefineCombination(new("ULS", CombinationKind.LinearAdd, [new("DEAD", 1.35), new("WIND", 1.5)])),
            new DefineCombination(new("ENV", CombinationKind.Envelope, [new("ULS", 1, true), new("DEAD", 1)]))]) == null, Status);
        await Idle();
        Editor.Analysis.Selected = Editor.Analysis.Cases[^1];
        await Editor.Analysis.Run();
        await Idle();
        await Press(Editor.Analysis.TablesCommand, Idle);
        var shown = Window.OwnedWindows.OfType<ResultTablesWindow>().Single();
        shown.Activate();
        var tables = (ResultTablesViewModel)shown.DataContext;
        await tables.Loading;
        await Task.Delay(150);
        Require(Keyboard.FocusedElement is FrameworkElement && shown.IsKeyboardFocusWithin, "The tables window did not take focus.");
        var seen = new HashSet<object> { Keyboard.FocusedElement! };
        while (Keyboard.FocusedElement is FrameworkElement at && at.MoveFocus(new(FocusNavigationDirection.Next)) && seen.Add(Keyboard.FocusedElement)) { }
        Require(seen.OfType<Button>().Any(b => b.IsCancel), "Close is out of reach of the keyboard.");
        foreach (var (source, kind) in new[] { (4, "Frame Forces"), (1, "Story Drifts"), (2, "Modal Periods and Participating Mass") })
        {
            tables.Source = tables.Sources[source];
            await tables.Loading;
            tables.Kind = tables.Kinds.Single(k => k.Text == kind);
            await tables.Loading;
            await Task.Delay(150);
            Require(shown.Grid.Items.Count > 0 && shown.Grid.Columns.Count == tables.Headers.Count, kind + " is empty.");
            Require(shown.Grid.ItemContainerGenerator.ContainerFromIndex(0) is DataGridRow row &&
                Math.Abs(row.ActualHeight - 26) < 0.01, "Expected a 26 DIP result row.");
            var realized = (DataGridRow)shown.Grid.ItemContainerGenerator.ContainerFromIndex(0);
            Require(Equals(realized.Background, shown.FindResource("Pane")), "Result row lost its theme surface.");
            if (shown.Grid.Items.Count > 1)
            {
                var first = (DataGridRow)shown.Grid.ItemContainerGenerator.ContainerFromIndex(0);
                var second = (DataGridRow)shown.Grid.ItemContainerGenerator.ContainerFromIndex(1);
                var pitch = second.TranslatePoint(default, first).Y;
                Require(Math.Abs(pitch - 26) < 0.01, $"Result row spacing is {pitch} DIP. Margin {first.Margin}, desired {first.DesiredSize}, height {first.Height}, minimum {shown.Grid.MinRowHeight}.");
            }
            UiTestHarness.CaptureWindow(shown, Path.ChangeExtension(File, kind.Split(' ')[0] + ".png"));
        }
        shown.Close();
        Capture();
    }
}
