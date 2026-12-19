using Microsoft.Win32;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor
{
    private readonly Button runButton;
    private bool singleLevel;
    private Action? syncLevel;

    private void ConfigurePlan()
    {
        var stories = session.Document.Definitions.Stories.OrderBy(s => s.Elevation).ToArray();
        if (stories.Length == 0) return;
        PlanTools.Visibility = Visibility.Visible;
        ActiveLevel.ItemsSource = stories.Select(s => $"{s.Id.Value}   {s.Elevation:G6} m").ToArray();
        ActiveLevel.SelectedIndex = locked && stories.Length > 1 ? 1 : 0;
        void SyncLevel()
        {
            viewport.Level = singleLevel && ActiveLevel.SelectedIndex >= 0 ? stories[ActiveLevel.SelectedIndex].Id : null;
            viewport.InvalidateVisual();
        }
        ActiveLevel.SelectionChanged += (_, _) =>
        {
            SyncLevel();
            if (singleLevel && !viewport.Camera.Plan) Project(true);
        };
        syncLevel = SyncLevel;
        SyncLevel();
        if (locked)
        {
            DrawMode.Visibility = Visibility.Collapsed;
            GridSnap.Visibility = Visibility.Collapsed;
            SnapText.Visibility = Visibility.Collapsed;
            return;
        }
        GridSnap.ItemsSource = new double[] { .05, .1, .25, .5, 1, 2, 5 };
        GridSnap.SelectedItem = 1d;
        DrawMode.ItemsSource = new[] { "Select", "Point", "Frame", "Column", "Floor", "Wall" };
        void UpdateMode()
        {
            viewport.ClearDraft();
            viewport.FirstPick = null;
            viewport.PlanPick = null;
            if (DrawMode.SelectedIndex > 0)
            {
                if (!viewport.Camera.GridEnabled || !viewport.Camera.Plan)
                {
                    viewport.Camera.GridEnabled = true;
                    Project(true);
                }
                viewport.Camera.GridStep = (double)GridSnap.SelectedItem;
                viewport.RectangleDraft = DrawMode.SelectedIndex == 4;
                viewport.PlanPick = xy => Guard(() => PickPlan(xy, stories[ActiveLevel.SelectedIndex]));
                PropertyMode.Visibility = Visibility.Collapsed;
            }
            if (selection == null) ShowDrawingHelp();
            UpdateTools();
            Status.Text = DrawHint();
            viewport.InvalidateVisual();
        }
        DrawMode.SelectionChanged += (_, _) => UpdateMode();
        ActiveLevel.SelectionChanged += (_, _) => UpdateMode();
        GridSnap.SelectionChanged += (_, _) => UpdateMode();
        DrawMode.SelectedIndex = session.Document.Points.IsEmpty ? 2 : 0;
    }

    private string DrawHint() => DrawMode.SelectedItem switch
    {
        "Frame" => "Click two grid intersections to draw a frame. Existing joints at those coordinates are reused.",
        "Point" => "Click the grid to place a point at the active level.",
        "Column" => "Click to draw a column from the active level up one story.",
        "Floor" => "Click two opposite corners of a rectangular floor.",
        "Wall" => "Click the start and end of a wall. It extends up one story.",
        _ => "Select an object to edit. Drag to pan in plan or orbit in 3D. Wheel to zoom."
    };

    private void ShowDrawingHelp()
    {
        Fields.Children.Clear();
        Fields.Children.Add(new TextBlock { Text = "Start drawing", FontSize = 19, FontWeight = FontWeights.SemiBold });
        foreach (var text in new[] { DrawHint(),
            "Use the level and snap controls above the plan. All levels are visible.",
            "Use the pencil tool on the left for exact coordinates or members between existing points.",
            "Press Esc to select and edit objects. Assign supports before running analysis." })
        {
            Fields.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap,
                Margin = new(0, 12, 0, 0), LineHeight = 20 });
        }
    }

    private void PickPlan(V3 xy, StoryDefinition level)
    {
        if (operation != null || DrawMode.SelectedItem is not string tool) return;
        if (tool is "Frame" or "Floor" or "Wall" && !viewport.FirstPick.HasValue)
        {
            viewport.FirstPick = xy;
            viewport.InvalidateVisual();
            Status.Text = $"Start ({xy.X:G6}, {xy.Y:G6}) m. Click the second point or press Esc to cancel.";
            return;
        }
        var first = viewport.FirstPick ?? xy;
        viewport.FirstPick = null;
        viewport.InvalidateVisual();
        _ = Busy(async token =>
        {
            var target = await Task.Run(() =>
            {
                var batch = PlanDrawing.Create(session.Document, tool, level.Id, first, xy, token);
                api.Execute(batch, token);
                return ((ModelCommand)batch.Last()).Target;
            }, token);
            await RefreshAsync(target, CancellationToken.None);
        });
    }

    private void NewDocument(Action examples)
    {
        var count = new TextBox { Text = "3" };
        var height = new TextBox { Text = "3" };
        var content = new StackPanel { Margin = new Thickness(20) };
        var dialog = new Window { Title = "New blank model", Owner = this, Width = 330,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, Background = Background, Foreground = Foreground, Content = content };
        content.Children.Add(new TextBlock { Text = "Stories above base" });
        content.Children.Add(count);
        content.Children.Add(new TextBlock { Text = "Typical height (m)", Margin = new(0, 12, 0, 0) });
        content.Children.Add(height);
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 8) };
        content.Children.Add(error);
        var create = new Button { Content = "Create model", IsDefault = true };
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(create);
        actions.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new(8, 0, 0, 0) });
        content.Children.Add(actions);
        create.Click += (_, _) =>
        {
            try
            {
                if (!int.TryParse(count.Text, out int levels) || !double.TryParse(height.Text, out double metres))
                {
                    throw new InvalidDataException("Enter a whole story count and a height in metres.");
                }
                var document = new Session(BlankModel.Create(levels, metres)) { LockAfterAnalysis = true };
                new PhysicalEditor(document, "Untitled", viewport.Dark, solver, examples).Show();
                dialog.DialogResult = true;
            }
            catch (Exception ex)
            {
                error.Text = ex.Message;
            }
        };
        dialog.ShowDialog();
    }

    private void OpenDocument(Action examples)
    {
        var dialog = new OpenFileDialog { Filter = "Physical model v2 or E2K|*.mstructural;*.e2k" };
        if (dialog.ShowDialog(this) != true) return;
        var file = dialog.FileName;
        _ = Busy(async token =>
        {
            var document = await Task.Run(() =>
            {
                var model = file.EndsWith(".e2k", StringComparison.OrdinalIgnoreCase)
                    ? BuildingText.ParsePhysical(File.ReadLines(file), token)
                    : NativeBuilding.ReadPhysical(file, token);
                return new Session(model, token: token) { LockAfterAnalysis = true };
            }, token);
            token.ThrowIfCancellationRequested();
            new PhysicalEditor(document, Path.GetFileName(file), viewport.Dark, solver, examples)
            {
                destination = file.EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase) ? file : null
            }.Show();
        });
    }
}
