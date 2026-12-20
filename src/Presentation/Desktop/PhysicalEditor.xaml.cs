using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Core.Diagnostics;
using Structural.Hosts.Viewport;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Structural.Hosts.Desktop;

/// <summary>Layout, menus, keys and the drawing surface of one editor. All state and work is in the ViewModels.</summary>
public sealed partial class PhysicalEditor : Window
{
    private readonly EditorViewModel editor;
    private readonly PhysicalViewport viewport;
    private readonly DialogService dialogs;
    private readonly List<Button> drawingButtons = [];
    private readonly List<Button> views = [];
    private DrawMemberViewModel? picking;
    private bool closing;
    private bool asking;

    internal PhysicalEditor(EditorStart start, IBuildingSolver solver, RecoveryStore? recovery = null)
    {
        bool dark = ThemePreference.Dark;
        editor = EditorFactory.Create(start, solver, new EditorWindows(this, solver, recovery), recovery?.Begin());
        DataContext = editor;
        InitializeComponent();
        viewport = new(editor.Document.Model, editor.Messages, dark, editor.Chosen) { Inspect = id => Try(() => editor.Inspect(id)) };
        AutomationProperties.SetAutomationId(viewport, "Editor.Viewport");
        ConfigurePalette(dark);
        Drawing.Child = viewport;
        editor.Chosen.Changed += ShowSelectionStatus;
        editor.Units.Changed += ShowSelectionStatus;
        viewport.MouseMove += (_, e) =>
        {
            if (!viewport.Camera.Plan || !viewport.Camera.GridEnabled) return;
            var xy = viewport.Camera.Snap(e.GetPosition(viewport), viewport.RenderSize);
            PlanPosition.Text = $"X {xy.X:0.###}   Y {xy.Y:0.###} m   Snap {viewport.Camera.GridStep:0.###} m";
        };
        viewport.MouseLeave += (_, _) => PlanPosition.Text = "";
        ShowSelectionStatus();
        dialogs = new(this, editor.Context, () => Resources);
        ConfigureMenus();
        editor.Refreshed += ShowModel;
        editor.Drawing.PropertyChanged += DrawingChanged;
        editor.Properties.PropertyChanged += PropertiesChanged;
        ShowDrawing();
        // A blank model opens ready to draw frames.
        if (editor.Document.Model.Points.IsEmpty && editor.Drawing.HasLevels) editor.Drawing.ToolIndex = 2;
        if (recovery != null) StartAutosave();
        Loaded += async (_, _) => await editor.Load();
        Closing += ConfirmClose;
        Closed += (_, _) =>
        {
            editor.Chosen.Changed -= ShowSelectionStatus;
            editor.Units.Changed -= ShowSelectionStatus;
            viewport.Detach();
            editor.Drawing.PropertyChanged -= DrawingChanged;
            editor.Properties.PropertyChanged -= PropertiesChanged;
            editor.Refreshed -= ShowModel;
            editor.Dispose();
        };
        PreviewKeyDown += HandleKey;
    }

    internal EditorViewModel Editor => editor;
    internal PhysicalViewport Viewport => viewport;
    internal DialogService Dialogs => dialogs;
    internal IReadOnlyList<Button> DrawingButtons => drawingButtons;
    internal IReadOnlyList<Button> ViewButtons => views;

    private void Try(Action action) => editor.Operation.Try(action);

    private void StartAutosave()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        timer.Tick += async (_, _) => await editor.Document.Autosave();
        timer.Start();
        Closed += (_, _) => timer.Stop();
    }

    private async void ConfirmClose(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (closing || UiTestHarness.Active && editor.Operation.IsIdle) return;
        if (editor.Operation.IsBusy)
        {
            editor.Operation.Cancel();
            e.Cancel = true;
            return;
        }
        if (!editor.Document.HasPendingWork) return;
        // Saving and ending the recovery copy take time, so this close is refused and repeated when they are done.
        e.Cancel = true;
        if (asking) return;
        asking = true;
        try
        {
            await Dispatcher.Yield();
            if (!await editor.Document.MayClose()) return;
            await editor.Document.EndRecovery();
            closing = true;
        }
        finally
        {
            asking = false;
        }
        Close();
    }

    private void HandleKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && viewport.IsMouseCaptured)
        {
            viewport.ReleaseMouseCapture();
            e.Handled = true;
            return;
        }
        if (editor.Operation.IsBusy) return;
        bool typing = e.OriginalSource is TextBox;
        ICommand? command = (e.Key, Keyboard.Modifiers) switch
        {
            (Key.Delete, ModifierKeys.None) when !typing => editor.Selection.DeleteCommand,
            (Key.Z, ModifierKeys.Control) when !typing => editor.Document.UndoCommand,
            (Key.Y, ModifierKeys.Control) when !typing => editor.Document.RedoCommand,
            _ => null
        };
        if (command != null)
        {
            if (command.CanExecute(null)) command.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && editor.Drawing.IsActive)
        {
            editor.Drawing.Stop();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && editor.Selection.Current == null && editor.Explorer.Rows.Length > 0)
        {
            SelectAgain();
            e.Handled = true;
        }
    }

    private void SelectAgain()
    {
        var row = editor.Explorer.Find(viewport.Selected) ?? editor.Explorer.Rows.FirstOrDefault();
        if (row != null) editor.Choose(row.Item.Id);
    }

    private void ShowSelectionStatus() =>
        SelectionStatus.Text = $"{editor.Chosen.Ids.Length} selected   /   {editor.Units.Current.Title}";

    internal void Project(bool plan)
    {
        if (!plan) editor.Drawing.Stop();
        PlanPosition.Text = "";
        viewport.Camera.Plan = plan;
        if (plan && viewport.Camera.GridEnabled) viewport.Camera.FitGrid(editor.Document.Model, viewport.RenderSize);
        else viewport.Camera.Fit();
        MarkTools();
        viewport.InvalidateVisual();
    }

    private void ShowModel()
    {
        viewport.ShowInspection(editor.Selection.Current?.Id);
        viewport.Model = editor.Document.Model;
        viewport.FrameLengths = editor.Explorer.Lengths;
        viewport.InvalidateVisual();
    }

    private void DrawingChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => ShowDrawing();

    private void PropertiesChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PropertiesViewModel.Content)) ShowProperties();
    }

    private void ShowDrawing()
    {
        var drawing = editor.Drawing;
        bool began = drawing.IsActive && viewport.PlanPick == null;
        viewport.Camera.GridStep = drawing.Snap;
        viewport.RectangleDraft = drawing.IsRectangle;
        viewport.FirstPick = drawing.First;
        viewport.PlanPick = drawing.IsActive ? xy => _ = editor.Drawing.Pick(xy) : null;
        bool level = viewport.Level != drawing.ShownLevel;
        viewport.Level = drawing.ShownLevel;
        if (began && (!viewport.Camera.GridEnabled || !viewport.Camera.Plan))
        {
            viewport.Camera.GridEnabled = true;
            Project(true);
        }
        else if (level && drawing.ShownLevel != null && !viewport.Camera.Plan && IsLoaded) Project(true);
        MarkTools();
        viewport.InvalidateVisual();
    }

    // Only a draw form between joints takes clicks on joints.
    private void ShowProperties()
    {
        PropertyScroll.ScrollToTop();
        if (picking != null) picking.PicksChanged -= ShowPicks;
        viewport.ClearDraft();
        picking = editor.Properties.Content as DrawMemberViewModel;
        if (picking == null) return;
        picking.PicksChanged += ShowPicks;
        viewport.PickCorner = id => editor.Operation.Status = picking.Pick(id);
    }

    private void ShowPicks()
    {
        viewport.Draft.Clear();
        viewport.Draft.AddRange(picking!.Picked);
        viewport.InvalidateVisual();
    }

    private void ObjectSelected(object sender, SelectionChangedEventArgs e)
    {
        if (Objects.SelectedItem != null) Objects.ScrollIntoView(Objects.SelectedItem);
    }

    private void BranchSelected(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(sender, e.OriginalSource) || sender is not TreeViewItem { DataContext: TreeNode node } branch) return;
        branch.BringIntoView();
        if (node.Target is { } id && editor.Selection.Current?.Id != id) editor.Choose(id);
    }

    private void Mark(Button button, bool active)
    {
        button.Background = active ? (Brush)FindResource("Chosen") : Brushes.Transparent;
        button.BorderBrush = active ? (Brush)FindResource("FocusLine") : Brushes.Transparent;
        AutomationProperties.SetItemStatus(button, active ? "Selected" : "");
    }

    private void MarkTools()
    {
        for (int i = 0; i < drawingButtons.Count; i++) Mark(drawingButtons[i], i == editor.Drawing.ToolIndex);
        for (int i = 0; i < views.Count; i++) Mark(views[i], viewport.Camera.Plan == (i == 0));
    }

    internal void ConfigurePalette(bool dark)
    {
        viewport.SetTheme(dark);
        MarkTools();
        // The tree draws its selection with system colours, which do not follow the theme.
        foreach (var key in new[] { SystemColors.HighlightBrushKey, SystemColors.InactiveSelectionHighlightBrushKey }) ModelTree.Resources[key] = FindResource("Chosen");
        foreach (var key in new[] { SystemColors.HighlightTextBrushKey, SystemColors.InactiveSelectionHighlightTextBrushKey }) ModelTree.Resources[key] = FindResource("Ink");
    }
}
