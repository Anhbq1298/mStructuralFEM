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
namespace Structural;

public sealed class Shell : FluentWindow
{
    readonly ShellViewModel vm = new(); readonly Workspace work;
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
    readonly BuildingStudy buildingStudy;
    public Shell(Workspace workspace, ILogger<Shell> logger, BuildingStudy studyService)
    {
        buildingStudy = studyService; DataContext = vm; status.SetBinding(TextBlock.TextProperty, "Status"); output.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding("Report") { Mode = System.Windows.Data.BindingMode.OneWay }); work = workspace; log = logger; saved = work.Model;
        Directory.CreateDirectory(folder);
        Width = 1280; Height = 820; MinWidth = 900; MinHeight = 600; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new("Segoe UI"); FontSize = 13;
        view = new Scene(work, Select);
        var root = new DockPanel();
        Content = root;
        ExtendsContentIntoTitleBar = true;
        var title = new Wpf.Ui.Controls.TitleBar();
        title.SetBinding(Wpf.Ui.Controls.TitleBar.TitleProperty, new System.Windows.Data.Binding("Title") { Source = this });
        DockPanel.SetDock(title, Dock.Top); root.Children.Add(title);
        ControlzEx.Theming.ThemeManager.Current.RegisterLibraryThemeProvider(Fluent.Theming.RibbonLibraryThemeProvider.DefaultInstance);
        var footer = new Border { Background = (Brush)FindResource("Accent"), Child = status };
        DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        DockPanel.SetDock(ribbon, Dock.Top); root.Children.Add(ribbon); root.Children.Add(dock);
        var tab = new Fluent.RibbonTabItem { Header = "Structure" };
        ribbon.Tabs.Add(tab);
        void Group(string label, params (string title, string icon, Action action)[] buttons)
        {
            var group = new Fluent.RibbonGroupBox { Header = label };
            tab.Groups.Add(group);
            foreach (var (title, icon, action) in buttons)
            {
                var button = new Fluent.Button { Header = title, LargeIcon = new TextBlock { Text = icon, FontFamily = new("Segoe MDL2 Assets"), FontSize = 21, Foreground = (Brush)FindResource("Accent") }, Command = new RelayCommand(() => Guard(action)) };
                group.Items.Add(button);
            }
        }
        Group("Project", ("New", "", () => Change(Structure.Empty, null)), ("Open", "", Open), ("Save", "", () => Save(false)), ("Save\u00a0as", "", () => Save(true)));
        Group("Edit", ("Undo", "", () => Edit(work.Undo)), ("Redo", "", () => Edit(work.Redo)), ("Delete", "", Delete));
        Group("Model", ("Joint", "\uEA3A", AddJoint), ("Bar", "\uE8AB", AddBar), ("Example", "", () => Change(Structure.Sample, null)));
        Group("View", ("Plan", "", () => Projection(true)), ("3D", "", () => Projection(false)), ("Shape", "\uE8CB", () => { view.Deform = !view.Deform; view.InvalidateVisual(); }), ("Fit", "", view.Fit), ("Theme", "", () => Theme(!dark)));
        Group("Linear static", ("Run", "", Analyze), ("Cancel", "", () => run?.Cancel()));
        Group("Building study", ("Study", "\uE8B7", () => OpenBuilding(false)), ("P-Delta", "\uE9D9", () => OpenBuilding(true)), ("Demo", "\uE80F", () => OpenBuilding(false, true)));
        LayoutAnchorablePane Pane(string name, object content, int w, int h)
        {
            var pane = new LayoutAnchorablePane();
            if (w > 0) pane.DockWidth = new(w); if (h > 0) pane.DockHeight = new(h);
            pane.Children.Add(new LayoutAnchorable { Title = name, Content = content, ContentId = name, CanClose = false, CanHide = false }); return pane;
        }
        var panel = new LayoutPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(Pane("Model explorer", tree, 208, 0));
        var center = new LayoutPanel { Orientation = Orientation.Vertical };
        document.Content = view; document.ContentId = "scene";
        var docs = new LayoutDocumentPane(); docs.Children.Add(document); center.Children.Add(docs);
        center.Children.Add(Pane("Analysis  /  Messages", output, 0, 182)); panel.Children.Add(center);
        panel.Children.Add(Pane("Properties", new ScrollViewer { Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, 268, 0));
        dock.Layout = new LayoutRoot { RootPanel = panel };
        tree.SelectedItemChanged += (_, e) => { if (e.NewValue is TreeViewItem { Tag: { } item }) Select(item); };
        Projection(false); Refresh();
        Loaded += (_, _) => Guard(() =>
        {
            var capture = Environment.GetEnvironmentVariable("MSTRUCT_CAPTURE");
            Theme(capture == null ? File.Exists(Path.Combine(folder, "dark")) : capture.Contains("Dark"));
            if (capture == null && File.Exists(LayoutFile)) RestoreLayout();
            if (capture != null)
            {
                if (capture.Contains("Building")) OpenBuilding(capture.Contains("Mass"), true, capture);
                else Capture(capture);
                return;
            }
            if (File.Exists(Recovery) && MessageBox.Show("Recover the last interrupted project?", "Recovery", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                work.Reset(ProjectFile.Read(Recovery)); Refresh();
            }
        });
        Closing += (_, e) => { if (!Confirm()) { e.Cancel = true; return; } run?.Cancel(); if (Environment.GetEnvironmentVariable("MSTRUCT_CAPTURE") == null) Guard(() => { new AvalonDock.Layout.Serialization.XmlLayoutSerializer(dock).Serialize(LayoutFile); File.Delete(Recovery); }); };
    }
    string LayoutFile => Path.Combine(folder, "layout.xml");
    void RestoreLayout()
    {
        var serializer = new AvalonDock.Layout.Serialization.XmlLayoutSerializer(dock);
        var items = dock.Layout.Descendents().OfType<LayoutContent>().ToDictionary(x => x.ContentId, x => x.Content);
        serializer.LayoutSerializationCallback += (_, e) => e.Content = items[e.Model.ContentId];
        try { serializer.Deserialize(LayoutFile); } catch (Exception e) { log.LogWarning(e, "Ignoring damaged layout"); }
    }
    async void Capture(string file)
    {
        await Task.Delay(700);
        Projection(true);
        Select(work.Model.Bars[0]);
        await Task.Delay(120);
        var modulus = fields.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<TextBox>()).Last();
        modulus.Text = "180000000000";
        fields.Children.OfType<System.Windows.Controls.Button>().Single().RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (work.Model.Bars[0].E != 180e9)
        {
            throw new InvalidOperationException("Bar edit failed.");
        }
        Edit(work.Undo);
        Projection(false);
        Select(work.Model.Joints[^1]);
        await Dispatcher.InvokeAsync(() => fields.UpdateLayout(), System.Windows.Threading.DispatcherPriority.Loaded);
        var input = fields.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<TextBox>()).Last();
        var apply = fields.Children.OfType<System.Windows.Controls.Button>().Single();
        if (!input.Focus() || !input.MoveFocus(new(FocusNavigationDirection.Next)) || !apply.IsKeyboardFocused
            || !apply.MoveFocus(new(FocusNavigationDirection.Previous)) || !input.IsKeyboardFocused)
        {
            throw new InvalidOperationException("Keyboard traversal between Fz and Apply failed.");
        }
        input.Text = "-60000";
        apply.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if (work.Model.Joints[^1].Fz != -60000) throw new InvalidOperationException("Apply failed");
        Edit(work.Undo);
        if (work.Model.Joints[^1].Fz != -120000) throw new InvalidOperationException("Undo failed");
        await work.Run(default);
        ShowResult();
        await Task.Delay(500);
        var bmp = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(this);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using (var stream = File.Create(file)) png.Save(stream);
        Close();
    }
    void Theme(bool value)
    {
        dark = value;
        ControlzEx.Theming.ThemeManager.Current.ChangeTheme(Application.Current, value ? "Dark.Purple" : "Light.Purple");
        Wpf.Ui.Appearance.ApplicationThemeManager.Apply(value ? Wpf.Ui.Appearance.ApplicationTheme.Dark : Wpf.Ui.Appearance.ApplicationTheme.Light);
        dock.Theme = value ? new Vs2013DarkTheme() : new Vs2013LightTheme();
        view.Background = (Brush)FindResource(value ? "Night" : "Paper");
        if (Environment.GetEnvironmentVariable("MSTRUCT_CAPTURE") != null) return; var flag = Path.Combine(folder, "dark"); if (value) File.WriteAllText(flag, "1"); else File.Delete(flag);
    }
    void Guard(Action action) { try { action(); } catch (Exception e) { log.LogError(e, "Command failed"); vm.Report = e.Message; MessageBox.Show(this, e.Message, "mStructural"); } }
    void Projection(bool plan) { document.Title = plan ? "Plan   /   XY" : "3D   /   Orthographic"; view.Plan = plan; view.Fit(); }
    bool Confirm()
    {
        if (work.Model == saved) return true;
        var answer = MessageBox.Show(this, "Save changes before continuing?", "Project", MessageBoxButton.YesNoCancel);
        if (answer == MessageBoxResult.No) return true;
        if (answer == MessageBoxResult.Yes) { bool ok = false; Guard(() => ok = Save(false)); return ok; }
        return false;
    }
    void Change(Structure m, string? file)
    {
        if (!Confirm()) return;
        ChangeAfterConfirmation(m, file);
    }
    void ChangeAfterConfirmation(Structure m, string? file)
    {
        run?.Cancel(); work.Reset(m); saved = m; path = file; Refresh(); view.Fit(); File.Delete(Recovery);
    }
    async void OpenBuilding(bool pd, bool sample = false, string? capture = null)
    {
        if (run != null) return;
        var dialog = new OpenFileDialog { Filter = "Building study|*.mstructural;*.e2k" };
        if (!sample && dialog.ShowDialog(this) != true) return;
        var input = sample ? (capture != null ? Environment.GetEnvironmentVariable("MSTRUCT_STUDY") : null) ?? Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k") : dialog.FileName;
        using var source = new CancellationTokenSource(); run = source;
        try
        {
            vm.Report = "Running building analysis...";
            var study = await Task.Run(() => buildingStudy.Read(input, pd, 6, source.Token));
            source.Token.ThrowIfCancellationRequested();
            var window = new BuildingWindow(study, Path.GetFileName(input)) { Owner = this };
            window.Show();
            vm.Report = "Building results opened separately.";
            if (capture != null) { await window.Capture(capture); window.Close(); Close(); }
        }
        catch (OperationCanceledException) { vm.Report = "Building study cancelled."; }
        catch (Exception e) { vm.Report = e.Message; log.LogError(e, "Building study failed"); if (capture != null) Application.Current.Shutdown(1); else MessageBox.Show(this, e.Message, "Building study"); }
        finally { run = null; }
    }
    void Open()
    {
        var d = new OpenFileDialog { Filter = "Structural project|*.mstruct" };
        if (d.ShowDialog(this) == true) { _ = ProjectFile.Read(d.FileName); if (!Confirm()) return; ChangeAfterConfirmation(ProjectFile.Read(d.FileName), d.FileName); }
    }
    bool Save(bool choose)
    {
        var file = path;
        if (choose || file == null)
        {
            var d = new SaveFileDialog { Filter = "Structural project|*.mstruct", DefaultExt = ".mstruct" };
            if (d.ShowDialog(this) != true) return false; file = d.FileName;
        }
        ProjectFile.Save(file, work.Model); path = file; saved = work.Model; UpdateTitle(); File.Delete(Recovery); return true;
    }
    void UpdateTitle() => Title = "mStructural    /    " + (Path.GetFileName(path) ?? "Untitled") + (saved != work.Model ? " *" : "") + "     •     Space truss";
    void Edit(Action edit)
    {
        edit(); run?.Cancel(); Refresh(); if (Environment.GetEnvironmentVariable("MSTRUCT_CAPTURE") == null) ProjectFile.Save(Recovery, work.Model);
    }
    void AddJoint()
    {
        var m = work.Model;
        var j = new Joint(m.Joints.Select(a => a.Id).DefaultIfEmpty().Max() + 1, 0, 0, 0);
        Edit(() => work.Edit(m with { Joints = m.Joints.Add(j) })); Select(j);
    }
    void AddBar()
    {
        var m = work.Model;
        foreach (var i in m.Joints) foreach (var j in m.Joints)
            if (i.Id < j.Id && (i.X, i.Y, i.Z) != (j.X, j.Y, j.Z) && !m.Bars.Any(b => (b.I, b.J) == (i.Id, j.Id) || (b.J, b.I) == (i.Id, j.Id)))
            {
                var b = new Bar(m.Bars.Select(a => a.Id).DefaultIfEmpty().Max() + 1, i.Id, j.Id);
                Edit(() => work.Edit(m with { Bars = m.Bars.Add(b) })); Select(b); return;
            }
        throw new InvalidOperationException("Create two distinct, unconnected joints first.");
    }
    void Delete()
    {
        var m = work.Model;
        if (selected is Joint j) Edit(() => work.Edit(m with { Joints = m.Joints.Remove(j) }));
        if (selected is Bar b) Edit(() => work.Edit(m with { Bars = m.Bars.Remove(b) }));
    }
    void Refresh()
    {
        UpdateTitle(); tree.Items.Clear();
        var m = work.Model;
        void Branch(string title, IEnumerable<object> list)
        {
            var node = new TreeViewItem { Header = title, IsExpanded = true };
            foreach (var a in list) node.Items.Add(new TreeViewItem { Header = a is Joint j ? $"Joint   {j.Id}" : $"B{((Bar)a).Id}     {((Bar)a).I} → {((Bar)a).J}", Tag = a });
            tree.Items.Add(node);
        }
        Branch($"Joints   ({m.Joints.Length})", m.Joints); Branch($"Truss bars   ({m.Bars.Length})", m.Bars);
        Select(m.Joints.LastOrDefault());
        vm.Status = $"  {m.Joints.Length} joints     /     {m.Bars.Length} bars             m   ·   N   ·   Pa              Drag to orbit    ·    Shift + drag to pan    ·    Wheel to zoom";
        vm.Report = "Ready    /    Linear elastic truss     •     Select a joint or bar to edit its properties.";
    }
    void Select(object? obj)
    {
        selected = obj; view.Selected = obj; view.InvalidateVisual(); fields.Children.Clear();
        if (obj == null) return;
        foreach (TreeViewItem branch in tree.Items) foreach (TreeViewItem child in branch.Items) if (Equals(child.Tag, obj) && !child.IsSelected) { child.IsSelected = true; return; }
        var m = work.Model;
        fields.Children.Add(new TextBlock { Text = obj is Joint j ? $"Joint   {j.Id}" : $"Bar   {((Bar)obj).Id}", FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 10) });
        var inputs = new Dictionary<string, Func<object>>();
        T Read<T>(string name) => (T)inputs[name]();
        foreach (var prop in obj.GetType().GetProperties())
        {
            var v = prop.GetValue(obj)!;
            if (prop.Name == "Id")
            {
                continue;
            }
            var row = new DockPanel { Margin = new(0, 2, 0, 2) };
            fields.Children.Add(row);
            var label = prop.Name switch { "X" or "Y" or "Z" => prop.Name + "  (m)", "Fx" or "Fy" or "Fz" => prop.Name + "  (N)", "Area" => "Area  (m²)", "E" => "E  (Pa)", "UX" or "UY" or "UZ" => "Lock " + prop.Name, _ => prop.Name };
            row.Children.Add(new TextBlock { Text = label, Width = 88, VerticalAlignment = VerticalAlignment.Center });
            if (v is bool flag)
            {
                var check = new System.Windows.Controls.CheckBox { IsChecked = flag };
                inputs.Add(prop.Name, () => check.IsChecked == true);
                row.Children.Add(check);
            }
            else
            {
                var box = new TextBox { Text = v.ToString(), MinWidth = 75 };
                inputs.Add(prop.Name, () => Convert.ChangeType(box.Text, prop.PropertyType)!);
                row.Children.Add(box);
            }
        }
        var apply = new System.Windows.Controls.Button { Content = "Apply changes", Margin = new(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
        fields.Children.Add(apply);
        apply.Click += (_, _) => Guard(() =>
        {
            object a = obj switch
            {
                Joint point => point with
                {
                    X = Read<double>(nameof(Joint.X)),
                    Y = Read<double>(nameof(Joint.Y)),
                    Z = Read<double>(nameof(Joint.Z)),
                    UX = Read<bool>(nameof(Joint.UX)),
                    UY = Read<bool>(nameof(Joint.UY)),
                    UZ = Read<bool>(nameof(Joint.UZ)),
                    Fx = Read<double>(nameof(Joint.Fx)),
                    Fy = Read<double>(nameof(Joint.Fy)),
                    Fz = Read<double>(nameof(Joint.Fz))
                },
                Bar bar => bar with
                {
                    I = Read<int>(nameof(Bar.I)),
                    J = Read<int>(nameof(Bar.J)),
                    Area = Read<double>(nameof(Bar.Area)),
                    E = Read<double>(nameof(Bar.E))
                },
                _ => throw new InvalidOperationException("Unsupported editor selection.")
            };
            Edit(() => work.Edit(obj is Joint joint ? m with { Joints = m.Joints.Replace(joint, (Joint)a) } : m with { Bars = m.Bars.Replace((Bar)obj, (Bar)a) }));
            Select(a);
        });
    }
    async void Analyze()
    {
        if (run != null) return;
        using var source = new CancellationTokenSource(); run = source;
        vm.Report = "Solving…";
        try { await work.Run(source.Token); ShowResult(); }
        catch (OperationCanceledException) { vm.Report = "Analysis cancelled."; }
        catch (Exception e) { vm.Report = e.Message; log.LogError(e, "Analysis failed"); }
        finally { run = null; view.InvalidateVisual(); }
    }
    void ShowResult()
    {
        if (work.Output is not { } r) return;
        view.InvalidateVisual();
        vm.Display(work.Model, r);
    }
}

