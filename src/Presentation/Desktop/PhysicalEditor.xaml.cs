using Structural.Analysis.AnalysisCases;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Application.StructuralAPI;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Win32;
using System.Collections.Immutable;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor : Window
{
    private readonly Session session;
    private readonly StructuralModel api;
    private readonly IBuildingSolver solver;
    private readonly IMessenger messages = new WeakReferenceMessenger();
    private readonly ModelExplorerViewModel explorer;
    private readonly ResultsViewModel results = new();
    private readonly PhysicalViewport viewport;
    private readonly Button undo;
    private readonly Button redo;
    private readonly Button remove;
    private readonly Button details;
    private readonly ComboBox analysis = new() { MinWidth = 123, VerticalAlignment = VerticalAlignment.Center };
    private readonly bool locked;
    private CancellationTokenSource? operation;
    private DocVersion saved;
    private string name;
    private StructuralObject? selection;
    private SourceInspector? inspector;
    private string? sourceError;
    private bool syncing;
    private bool Dirty => saved != session.Document.Version;

    internal PhysicalEditor(Session session, string name, bool dark, IBuildingSolver solver, Action? examples = null)
    {
        InitializeComponent();
        this.session = session;
        api = new(session);
        this.solver = solver;
        this.name = name;
        saved = session.Document.Version;
        locked = session.Document.Imported != null;
        explorer = new(messages);
        viewport = new(session.Document, messages, dark);
        Drawing.Child = viewport;
        AutomationProperties.SetAutomationId(viewport, "Editor.Viewport");
        messages.Register<PhysicalEditor, SelectionChanged>(this, static (window, message) => window.Select(message.Id));
        Summary.DataContext = results;
        Summary.SetBinding(TextBlock.TextProperty, nameof(ResultsViewModel.Summary));
        Objects.SelectionChanged += (_, _) =>
        {
            if (!syncing && Objects.SelectedItem is ModelRow row)
            {
                if (DrawMode.SelectedIndex > 0) DrawMode.SelectedIndex = 0;
                explorer.Select(row.Item.Id);
            }
        };
        PropertyMode.SelectionChanged += (_, _) =>
        {
            if (selection != null) ShowSelection(selection);
        };
        Filter.TextChanged += (_, _) => FilterRows();
        Button Tool(Panel panel, string label, Action action, bool accent = false)
        {
            var button = new Button
            {
                Content = label,
                Margin = new(0, 0, 5, 4),
                MinHeight = 32,
                Padding = new(11, 5, 11, 5),
                VerticalAlignment = VerticalAlignment.Center
            };
            if (accent)
            {
                button.Background = (Brush)FindResource("Accent");
                button.Foreground = Brushes.White;
                button.FontWeight = FontWeights.SemiBold;
            }
            AutomationProperties.SetAutomationId(button, "Editor." + label.Replace(" ", ""));
            button.Click += (_, _) => Guard(action);
            panel.Children.Add(button);
            return button;
        }
        if (examples != null)
        {
            Tool(Tools, "New", () => NewDocument(examples));
            Tool(Tools, "Open", () => OpenDocument(examples));
            Tool(Tools, "Examples", examples);
        }
        Tool(Tools, "Save as", SaveAs);
        undo = Tool(Tools, "Undo", () => Navigate(false));
        redo = Tool(Tools, "Redo", () => Navigate(true));
        remove = Tool(Tools, "Delete", Delete);
        Tools.Children.Add(new TextBlock { Text = "By coordinates / ID", VerticalAlignment = VerticalAlignment.Center,
            Margin = new(8, 0, 8, 4), Opacity = .75 });
        foreach (var kind in new[] { "Point", "Frame", "Floor", "Wall" })
        {
            Tool(Tools, kind, () => BeginDraw(kind)).IsEnabled = !locked;
        }
        Tool(Tools, "Plan", () => Project(true));
        Tool(Tools, "3D", () => Project(false));
        Tool(Tools, "Fit", () => Project(viewport.Camera.Plan));
        analysis.ItemsSource = new[] { "Gravity", "Gravity + 6 modes", "P-Delta + 6 modes" };
        analysis.SelectedIndex = 1;
        analysis.Margin = new(0, 0, 8, 4);
        AutomationProperties.SetAutomationId(analysis, "Analysis.Case");
        AnalysisTools.Children.Add(analysis);
        runButton = Tool(AnalysisTools, "Run", () => _ = RunAnalysis(), true);
        details = Tool(AnalysisTools, "Results", ShowResults);
        if (!locked && (examples != null || session.Document.Points.IsEmpty)) ConfigurePlan();
        Closing += (_, e) =>
        {
            if (operation != null)
            {
                operation.Cancel();
                e.Cancel = true;
                return;
            }
            if (!UiTestHarness.Active && Dirty && MessageBox.Show(this, "Discard unsaved changes? Choose No to return and use Save as.",
                "Physical model", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                e.Cancel = true;
            }
        };
        Loaded += async (_, _) => await Busy(token => RefreshAsync(null, token));
        PreviewKeyDown += (_, e) =>
        {
            if (operation == null && e.Key == Key.Escape && DrawMode.SelectedIndex > 0)
            {
                DrawMode.SelectedIndex = 0;
                e.Handled = true;
                return;
            }
            if (operation == null && e.Key == Key.Escape && selection == null && explorer.Rows.Length > 0)
            {
                explorer.Select(explorer.Rows.FirstOrDefault(row => row.Item.Id == viewport.Selected)?.Item.Id ?? explorer.Rows.First().Item.Id);
                e.Handled = true;
                return;
            }
            if (operation != null || Keyboard.Modifiers != ModifierKeys.Control || e.OriginalSource is TextBox)
            {
                return;
            }
            if (e.Key is Key.Z or Key.Y)
            {
                Navigate(e.Key == Key.Y);
                e.Handled = true;
            }
        };
    }

    private void Project(bool plan)
    {
        if (!plan && DrawMode.SelectedIndex > 0) DrawMode.SelectedIndex = 0;
        viewport.Camera.Plan = plan;
        if (plan && viewport.Camera.GridEnabled) viewport.Camera.FitGrid(session.Document, viewport.RenderSize);
        else viewport.Camera.Fit();
        viewport.InvalidateVisual();
    }

    private void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Status.Text = ex.Message;
        }
    }

    private void StopClick(object sender, RoutedEventArgs e) => operation?.Cancel();

    private async Task Busy(Func<CancellationToken, Task> action)
    {
        if (operation != null)
        {
            return;
        }
        using var source = new CancellationTokenSource();
        operation = source;
        PlanTools.IsEnabled = false;
        Tools.IsEnabled = false;
        AnalysisTools.IsEnabled = false;
        Body.IsEnabled = false;
        Stop.Visibility = Visibility.Visible;
        try
        {
            await action(source.Token);
        }
        catch (OperationCanceledException)
        {
            Status.Text = "Cancelled";
        }
        catch (Exception ex)
        {
            Status.Text = ex.Message;
        }
        finally
        {
            operation = null;
            PlanTools.IsEnabled = true;
            Tools.IsEnabled = true;
            AnalysisTools.IsEnabled = true;
            Body.IsEnabled = true;
            Stop.Visibility = Visibility.Collapsed;
            results.Refresh(session.Output);
            details.IsEnabled = session.Output != null;
        }
    }

    private void FilterRows()
    {
        syncing = true;
        Objects.ItemsSource = explorer.Rows.Where(r => r.Caption.Contains(Filter.Text, StringComparison.CurrentCultureIgnoreCase)).ToList();
        syncing = false;
    }

    private async Task RefreshAsync(ObjectId? preferred, CancellationToken token)
    {
        viewport.FirstPick = null;
        var model = session.Document;
        await Task.Run(() => explorer.Refresh(model, token), token);
        if (inspector == null && model.Imported?.Input is { } input &&
            input.SourceRecords.Any(r => r.Type == "UNITS"))
        {
            try
            {
                inspector = await Task.Run(() => new SourceInspector(model, token), token);
            }
            catch (InvalidDataException error)
            {
                sourceError = error.Message;
            }
        }
        viewport.Model = model;
        viewport.InvalidateVisual();
        Heading.Text = name + (Dirty ? "  *" : "");
        Counts.Text = $"Physical model    /    {model.Points.Length} points    ·    {model.Frames.Length} frames    ·    {model.Areas.Length} areas    /    SI";
        Title = "mStructural   /   " + Heading.Text;
        Filter.Clear();
        FilterRows();
        undo.IsEnabled = session.History.CanUndo;
        redo.IsEnabled = session.History.CanRedo;
        var row = explorer.Rows.FirstOrDefault(r => r.Item.Id == preferred) ?? explorer.Rows.FirstOrDefault();
        runButton.IsEnabled = model.Frames.Length + model.Areas.Length > 0;
        runButton.ToolTip = runButton.IsEnabled ? null : "Draw a member or area before analysis.";
        ToolTipService.SetShowOnDisabled(runButton, true);
        if (row == null)
        {
            viewport.ClearDraft();
            Fields.Children.Clear();
            if (viewport.Camera.GridEnabled) ShowDrawingHelp();
            selection = null;
            remove.IsEnabled = false;
        }
        else
        {
            explorer.Select(row.Item.Id);
        }
        if (viewport.PlanPick != null)
        {
            Status.Text = DrawHint();
            return;
        }
        Status.Text = sourceError ?? (locked ? "Imported mesh locked. Regenerate its preparation to change geometry." :
            "Select an object to edit. Drag to orbit, Shift-drag to pan, wheel to zoom. Preview results.");
    }

    private void Select(ObjectId id)
    {
        viewport.ClearDraft();
        var row = explorer.Rows.First(r => r.Item.Id == id);
        selection = row.Item;
        syncing = true;
        if (!Objects.Items.Contains(row))
        {
            Filter.Clear();
        }
        Objects.SelectedItem = row;
        Objects.ScrollIntoView(row);
        syncing = false;
        remove.IsEnabled = !locked;
        ShowSelection(row.Item);
    }

    private void ShowSelection(StructuralObject item)
    {
        bool hasSource = inspector?.Contains(item.Id) == true;
        PropertyMode.Visibility = hasSource ? Visibility.Visible : Visibility.Collapsed;
        if (hasSource && PropertyMode.SelectedIndex == 0)
        {
            Fields.IsEnabled = true;
            inspector!.Render(Fields, item.Id);
            PropertyScroll.ScrollToTop();
            Status.Text = "Read-only export. Source assignments may differ from the native preview.";
            return;
        }
        ShowForm(PropertiesViewModel.Edit(session.Document, item));
        if (locked) Status.Text = sourceError ?? "Prepared mesh locked. Native preview values may differ from the export.";
    }

    private void ShowForm(PropertiesViewModel form)
    {
        PropertyEditor.Render(Fields, form, () => Guard(() => _ = Commit(form.Commands())));
        PropertyScroll.ScrollToTop();
        Fields.IsEnabled = !locked;
    }

    private void BeginDraw(string kind)
    {
        if (DrawMode.SelectedIndex > 0) DrawMode.SelectedIndex = 0;
        var form = PropertiesViewModel.Draw(session.Document, kind);
        ShowForm(form);
        selection = null;
        remove.IsEnabled = false;
        viewport.ClearDraft();
        Status.Text = "Enter a label, choose a story and apply the global coordinates. Esc cancels drawing.";
        if (kind == "Point")
        {
            return;
        }
        var choices = Fields.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<ComboBox>())
            .Where(box => AutomationProperties.GetAutomationId(box) is "Property.I" or "Property.J" or "Property.K" or "Property.L")
            .ToArray();
        Status.Text = "Pick points in order in the view or choose them in Properties. Enter a label and story before applying.";
        viewport.PickCorner = id =>
        {
            if (viewport.Draft.Count == choices.Length)
            {
                viewport.Draft.Clear();
                if (choices.Length == 4)
                {
                    choices.Last().SelectedIndex = 0;
                }
            }
            if (viewport.Draft.Contains(id))
            {
                Status.Text = "Pick a different point.";
                return;
            }
            var choice = choices[viewport.Draft.Count];
            choice.SelectedItem = choice.Items.Cast<Option>().Single(o => Equals(o.Value, id));
            viewport.Draft.Add(id);
            viewport.InvalidateVisual();
            Status.Text = $"Picked {viewport.Draft.Count} of {choices.Length} points. Check the story and label before applying.";
        };
    }

    private async Task Commit(ImmutableArray<IModelCommand> batch)
    {
        await Busy(async token =>
        {
            await Task.Run(() => api.Execute(batch, token), token);
            await RefreshAsync((batch.First() as ModelCommand)?.Target, CancellationToken.None);
        });
    }

    private void Navigate(bool forward)
    {
        if (operation != null)
        {
            return;
        }
        if (forward)
        {
            api.Redo();
        }
        else
        {
            api.Undo();
        }
        _ = Busy(_ => RefreshAsync(selection?.Id, CancellationToken.None));
    }

    private void Delete()
    {
        if (selection is { } item)
        {
            IModelCommand command = item is PointObject ? new DeletePoint(item.Id) : new DeleteMember(item.Id);
            _ = Commit([command]);
        }
    }

    private void SaveAs()
    {
        var dialog = new SaveFileDialog { Filter = "Physical model|*.mstructural", DefaultExt = ".mstructural" };
        if (dialog.ShowDialog(this) == true)
        {
            string file = dialog.FileName;
            _ = Busy(async token =>
            {
                await Task.Run(() => NativeBuilding.SavePhysical(file, session.Document, token), token);
                saved = session.Document.Version;
                name = Path.GetFileName(dialog.FileName);
                Heading.Text = name;
                Title = "mStructural   /   " + name;
                Status.Text = "Saved " + dialog.FileName;
            });
        }
    }

    private async Task RunAnalysis()
    {
        await Busy(async token =>
        {
            Status.Text = "Running preview analysis…";
            results.Refresh(null);
            var selected = CaseFactory.Study(analysis.SelectedIndex == 0 ? 0 : 6,
                analysis.SelectedIndex == 2 ? Tangent.StoryMass : Tangent.Elastic);
            await api.Analyze.RunAnalysis(solver, selected, token);
            Status.Text = "Preview complete. Open Results to inspect reactions and participating mass.";
        });
    }

    private void ShowResults()
    {
        if (session.Output is { } result && result.Version == session.Document.Version)
        {
            new BuildingWindow(result.Study, $"{name} · snapshot {result.Version.Value.ToString("N")[..8]}") { Owner = this }.ShowDialog();
        }
    }
}
