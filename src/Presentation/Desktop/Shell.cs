using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Application.Queries;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Themes;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using FluentWindow = Wpf.Ui.Controls.FluentWindow;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = System.Windows.Controls.TextBox;
using TreeView = System.Windows.Controls.TreeView;
using TreeViewItem = System.Windows.Controls.TreeViewItem;
using MessageBox = System.Windows.MessageBox;
namespace Structural.Hosts.Desktop;

public sealed partial class Shell : FluentWindow
{
    readonly ShellViewModel vm = new();
    readonly Workspace work;
    readonly IBuildingSolver buildingSolver;
    readonly ILogger<Shell> log;
    readonly DockingManager dock = new();
    readonly TreeView tree = new();
    readonly StackPanel fields = new() { Margin = new(12) };
    readonly TextBox output = new() { IsReadOnly = true, FontFamily = new("Consolas"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly TextBlock status = new() { Margin = new(12, 4, 12, 4), Foreground = Brushes.White };
    readonly Scene view;
    readonly Fluent.Ribbon ribbon = new() { IsQuickAccessToolBarVisible = false };
    readonly LayoutDocument document = new() { CanClose = false };
    readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "mStructural.Native");
    string Recovery => Path.Combine(folder, "recovery.mstruct");
    Structure saved;
    string? path;
    object? selected;
    CancellationTokenSource? run;
    bool dark;
    readonly StudyQuery buildingStudy;
    public Shell(Workspace workspace, ILogger<Shell> logger, StudyQuery studyService, IBuildingSolver solver)
    {
        buildingSolver = solver;
        buildingStudy = studyService;
        DataContext = vm;
        status.SetBinding(TextBlock.TextProperty, "Status");
        output.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding("Report") { Mode = System.Windows.Data.BindingMode.OneWay });
        work = workspace;
        log = logger;
        saved = work.Model;
        Directory.CreateDirectory(folder);
        Width = 1280;
        Height = 820;
        MinWidth = 900;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new("Segoe UI");
        FontSize = 13;
        view = new Scene(() => (work.Model, work.Output), Select);
        System.Windows.Automation.AutomationProperties.SetAutomationId(tree, "Truss.Explorer");
        System.Windows.Automation.AutomationProperties.SetAutomationId(view, "Truss.Viewport");
        System.Windows.Automation.AutomationProperties.SetAutomationId(output, "Truss.Results");
        var root = new DockPanel();
        Content = root;
        ExtendsContentIntoTitleBar = true;
        var title = new Wpf.Ui.Controls.TitleBar();
        title.SetBinding(Wpf.Ui.Controls.TitleBar.TitleProperty, new System.Windows.Data.Binding("Title") { Source = this });
        DockPanel.SetDock(title, Dock.Top);
        root.Children.Add(title);
        ControlzEx.Theming.ThemeManager.Current.RegisterLibraryThemeProvider(Fluent.Theming.RibbonLibraryThemeProvider.DefaultInstance);
        var footer = new Border { Background = (Brush)FindResource("Accent"), Child = status };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        DockPanel.SetDock(ribbon, Dock.Top);
        root.Children.Add(ribbon);
        root.Children.Add(dock);
        var tab = new Fluent.RibbonTabItem { Header = "Structure" };
        ribbon.Tabs.Add(tab);
        void Group(string label, params (string title, string icon, Action action)[] buttons)
        {
            var group = new Fluent.RibbonGroupBox { Header = label };
            tab.Groups.Add(group);
            foreach (var (title, icon, action) in buttons)
            {
                var button = new Fluent.Button { Header = title, LargeIcon = new TextBlock { Text = icon, FontFamily = new("Segoe MDL2 Assets"), FontSize = 21, Foreground = (Brush)FindResource("Accent") }, Command = new RelayCommand(() => Guard(action)) };
                System.Windows.Automation.AutomationProperties.SetAutomationId(button, "Ribbon." + title);
                group.Items.Add(button);
            }
        }
        Group("Project", ("New", "", () => Change(Structure.Empty, null)), ("Open", "", Open), ("Save", "", () => Save(false)), ("Save\u00a0as", "", () => Save(true)));
        Group("Edit", ("Undo", "", () => Edit(work.Undo)), ("Redo", "", () => Edit(work.Redo)), ("Delete", "", Delete));
        Group("Model", ("Joint", "\uEA3A", AddJoint), ("Bar", "\uE8AB", AddBar), ("Example", "", () => Change(Structure.Sample, null)));
        Group("View", ("Plan", "", () => Projection(true)), ("3D", "", () => Projection(false)), ("Shape", "\uE8CB", () =>
        {
            view.Deform = !view.Deform;
            view.InvalidateVisual();
        }
        ), ("Fit", "", view.Fit), ("Theme", "", () => Theme(!dark)));
        Group("Linear static", ("Run", "", Analyze), ("Cancel", "", () => run?.Cancel()));
        Group("Building study", ("Study", "\uE8B7", () => OpenBuilding(false)), ("P-Delta", "\uE9D9", () => OpenBuilding(true)), ("Demo", "\uE80F", () => OpenBuilding(false, true)));
        tab = new Fluent.RibbonTabItem { Header = "Physical model" };
        ribbon.Tabs.Add(tab);
        Group("Version 2", ("New model", "\uE710", () => OpenPhysical("New")),
            ("Edit file", "\uE8B7", () => OpenPhysical("Open")),
            ("Edit demo", "\uE80F", () => OpenPhysical("Demo")));
        LayoutAnchorablePane Pane(string name, object content, int w, int h)
        {
            var pane = new LayoutAnchorablePane();
            if (w > 0)
                pane.DockWidth = new(w);
            if (h > 0)
                pane.DockHeight = new(h);
            pane.Children.Add(new LayoutAnchorable { Title = name, Content = content, ContentId = name, CanClose = false, CanHide = false });
            return pane;
        }
        var panel = new LayoutPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(Pane("Model explorer", tree, 208, 0));
        var center = new LayoutPanel { Orientation = Orientation.Vertical };
        document.Content = view;
        document.ContentId = "scene";
        var docs = new LayoutDocumentPane();
        docs.Children.Add(document);
        center.Children.Add(docs);
        center.Children.Add(Pane("Analysis  /  Messages", output, 0, 182));
        panel.Children.Add(center);
        panel.Children.Add(Pane("Properties", new ScrollViewer { Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, 268, 0));
        dock.Layout = new LayoutRoot { RootPanel = panel };
        tree.SelectedItemChanged += (_, e) => { if (e.NewValue is TreeViewItem { Tag: { } item }) Select(item); };
        Projection(false);
        Refresh();
        Loaded += (_, _) => Guard(OnLoaded);
        Closing += OnClosing;
    }
}
