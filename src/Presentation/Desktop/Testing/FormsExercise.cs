using Structural.Application.Interop;
using Structural.Hosts.Viewport;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

/// <summary>Opens every registered form with all objects selected, walks the keyboard focus and captures it.</summary>
internal sealed class FormsExercise(PhysicalEditor window, string file) : EditorExercise(window, file)
{
    public override async Task Run()
    {
        await Idle();
        var before = Model.Version;
        Editor.Selection.AllCommand.Execute(null);
        var menus = Window.MainMenu.Items.OfType<MenuItem>().ToArray();
        foreach (var form in FormRegistry.All)
        {
            var parent = menus.Single(m => m.Header.ToString()!.Replace("_", "") == form.Menu.Split('/')[0]);
            foreach (var part in form.Menu.Split('/').Skip(1)) parent = parent.Items.OfType<MenuItem>().Single(m => Equals(m.Header, part));
            Require(parent.Items.OfType<MenuItem>().Any(m => Equals(m.Header, form.Title + "...")), form.Id + " has no menu item.");
        }
        var folder = Path.Combine(Path.GetTempPath(), "mStructural-" + Guid.NewGuid().ToString("N"));
        var store = new RecoveryStore(folder);
        try
        {
            store.Begin().Leave(Model, "Tower.mstructural");
            var recovery = App.Recovery(Window, new Structural.Analysis.AnalysisCases.BuildingAnalysis(), store);
            foreach (var form in FormRegistry.All.Concat(DefinitionFamilies.Every.Select(f => DefinitionFamilies.Resolve(new(f.Kind, null, null)))).Append(FormRegistry.NewModel(_ => { })).Append(recovery)) await Visit(form);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
        var prompt = new UnsavedWindow(Window, "Tower.mstructural");
        prompt.Show();
        await Task.Delay(120);
        UiTestHarness.CaptureWindow(prompt, Path.ChangeExtension(File, "Unsaved.png"));
        prompt.Close();
        Window.Viewport.ColorBy = ColorMode.Section;
        Editor.Chosen.Set(Model.Frames.Take(2).Select(f => f.Id));
        await Task.Delay(100);
        Capture(Path.ChangeExtension(File, "View.png"));
        Require(Model.Version == before, "Opening a form changed the model.");
    }

    private async Task Visit(FormDescriptor form)
    {
        var dialog = Window.Dialogs.Create(form);
        dialog.Show();
        // Windows can still be activating the owner after the preceding dialog closes.
        for (int attempt = 0; attempt < 10; attempt++)
        {
            dialog.Activate();
            await Task.Delay(120);
            if (dialog.IsKeyboardFocusWithin) break;
        }
        var first = Keyboard.FocusedElement as FrameworkElement;
        Require(first != null && dialog.IsKeyboardFocusWithin, form.Id + " did not take focus.");
        var seen = new HashSet<object> { first! };
        while (Keyboard.FocusedElement is FrameworkElement at && at.MoveFocus(new(FocusNavigationDirection.Next)) && dialog.IsKeyboardFocusWithin && seen.Add(Keyboard.FocusedElement)) { }
        Require(seen.OfType<Button>().Any(b => b.IsCancel), form.Id + " does not reach Close from the keyboard.");
        first!.Focus();
        await Task.Delay(60);
        UiTestHarness.CaptureWindow(dialog, Path.ChangeExtension(File, form.Id + ".png"));
        dialog.Close();
    }
}
