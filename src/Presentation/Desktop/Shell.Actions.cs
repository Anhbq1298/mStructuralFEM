using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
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

public sealed partial class Shell
{
    private void OnLoaded()
    {
        Theme(UiTestHarness.Active ? UiTestHarness.Dark : File.Exists(Path.Combine(folder, "dark")));
        if (RunHarness())
        {
            return;
        }
        if (File.Exists(LayoutFile))
        {
            RestoreLayout();
        }
        if (File.Exists(Recovery) && MessageBox.Show("Recover the last interrupted project?", "Recovery", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
        {
            work.Reset(ProjectFile.Read(Recovery));
            Refresh();
        }
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!Confirm())
        {
            e.Cancel = true;
            return;
        }
        run?.Cancel();
        if (!UiTestHarness.Active)
        {
            Guard(() =>
            {
                new AvalonDock.Layout.Serialization.XmlLayoutSerializer(dock).Serialize(LayoutFile);
                File.Delete(Recovery);
            });
        }
    }

    string LayoutFile => Path.Combine(folder, "layout.xml");
    void RestoreLayout()
    {
        var serializer = new AvalonDock.Layout.Serialization.XmlLayoutSerializer(dock);
        var items = dock.Layout.Descendents().OfType<LayoutContent>().ToDictionary(x => x.ContentId, x => x.Content);
        serializer.LayoutSerializationCallback += (_, e) => e.Content = items[e.Model.ContentId];
        try
        {
            serializer.Deserialize(LayoutFile);
        }
        catch (Exception e) { log.LogWarning(e, "Ignoring damaged layout"); }
    }
    private async void OpenPhysical(string mode)
    {
        if (run != null)
        {
            return;
        }
        var dialog = new OpenFileDialog { Filter = "Physical model v2 or E2K|*.mstructural;*.e2k" };
        if (mode == "Open" && dialog.ShowDialog(this) != true)
        {
            return;
        }
        var file = mode == "Open" ? dialog.FileName :
            mode == "SourceCapture" ? UiTestHarness.StudyPath ?? throw new InvalidDataException("Missing capture input.") :
            Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k");
        using var source = new CancellationTokenSource();
        run = source;
        try
        {
            var session = await Task.Run(() =>
            {
                var model = file.EndsWith(".e2k", StringComparison.OrdinalIgnoreCase)
                    ? BuildingText.ParsePhysical(File.ReadLines(file), source.Token)
                    : NativeBuilding.ReadPhysical(file, source.Token);
                if (mode == "New")
                {
                    var defs = model.Definitions;
                    var slab = new SlabSection(new("Slab 150"), defs.Materials.First().Id, 0.15);
                    model = model with
                    {
                        Version = DocVersion.New(),
                        Points = [],
                        Frames = [],
                        Areas = [],
                        Definitions = defs with
                        {
                            ShellSections = [.. defs.ShellSections, slab]
                        }
                    };
                }
                return new Session(model, token: source.Token);
            }, source.Token);
            source.Token.ThrowIfCancellationRequested();
            var name = mode == "New" ? "Untitled · Three-story template" : Path.GetFileName(file);
            var editor = new PhysicalEditor(session, name, dark, buildingSolver) { Owner = this };
            AttachHarness(editor);
            editor.ShowDialog();
        }
        catch (OperationCanceledException)
        {
            vm.Report = "Opening cancelled.";
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Opening physical editor failed");
            vm.Report = ex.Message;
            if (UiTestHarness.Active)
            {
                Console.Error.WriteLine(ex);
                System.Windows.Application.Current.Shutdown(1);
                return;
            }
            MessageBox.Show(this, ex.Message, "Physical model");
        }
        finally
        {
            run = null;
        }
    }
    void Theme(bool value)
    {
        dark = value;
        ControlzEx.Theming.ThemeManager.Current.ChangeTheme(System.Windows.Application.Current, value ? "Dark.Purple" : "Light.Purple");
        Wpf.Ui.Appearance.ApplicationThemeManager.Apply(value ? Wpf.Ui.Appearance.ApplicationTheme.Dark : Wpf.Ui.Appearance.ApplicationTheme.Light);
        dock.Theme = value ? new Vs2013DarkTheme() : new Vs2013LightTheme();
        view.Background = (Brush)FindResource(value ? "Night" : "Paper");
        if (UiTestHarness.Active)
            return;
        var flag = Path.Combine(folder, "dark");
        if (value)
            File.WriteAllText(flag, "1");
        else
            File.Delete(flag);
    }
    void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            log.LogError(e, "Command failed");
            vm.Report = e.Message;
            MessageBox.Show(this, e.Message, "mStructural");
        }
    }
    void Projection(bool plan)
    {
        document.Title = plan ? "Plan   /   XY" : "3D   /   Orthographic";
        view.Plan = plan;
        view.Fit();
    }
    bool Confirm()
    {
        if (work.Model == saved)
            return true;
        var answer = MessageBox.Show(this, "Save changes before continuing?", "Project", MessageBoxButton.YesNoCancel);
        if (answer == MessageBoxResult.No)
            return true;
        if (answer == MessageBoxResult.Yes)
        {
            bool ok = false;
            Guard(() => ok = Save(false));
            return ok;
        }
        return false;
    }
    void Change(Structure m, string? file)
    {
        if (!Confirm())
            return;
        ChangeAfterConfirmation(m, file);
    }
    void ChangeAfterConfirmation(Structure m, string? file)
    {
        run?.Cancel();
        work.Reset(m);
        saved = m;
        path = file;
        Refresh();
        view.Fit();
        File.Delete(Recovery);
    }
    async void OpenBuilding(bool pd, bool sample = false, string? capture = null)
    {
        if (run != null)
            return;
        var dialog = new OpenFileDialog { Filter = "Building study|*.mstructural;*.e2k" };
        if (!sample && dialog.ShowDialog(this) != true)
            return;
        var input = sample ? (capture != null ? UiTestHarness.StudyPath : null) ?? Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k") : dialog.FileName;
        using var source = new CancellationTokenSource();
        run = source;
        try
        {
            vm.Report = "Running building analysis...";
            var study = await Task.Run(() => buildingStudy.Read(input, CaseFactory.Study(6, pd ? Tangent.StoryMass : Tangent.Elastic), source.Token));
            source.Token.ThrowIfCancellationRequested();
            var window = new BuildingWindow(study, Path.GetFileName(input)) { Owner = this };
            window.Show();
            vm.Report = "Building results opened separately.";
            if (capture != null)
            {
                await window.Capture(capture);
                window.Close();
                Close();
            }
        }
        catch (OperationCanceledException) { vm.Report = "Building study cancelled."; }
        catch (Exception e)
        {
            vm.Report = e.Message;
            log.LogError(e, "Building study failed");
            if (capture != null)
            {
                System.Windows.Application.Current.Shutdown(1);
                return;
            }
            MessageBox.Show(this, e.Message, "Building study");
        }
        finally { run = null; }
    }
    void Open()
    {
        var d = new OpenFileDialog { Filter = "Structural project|*.mstruct" };
        if (d.ShowDialog(this) == true)
        {
            var model = ProjectFile.Read(d.FileName);
            if (Confirm())
            {
                ChangeAfterConfirmation(model, d.FileName);
            }
        }
    }
    bool Save(bool choose)
    {
        var file = path;
        if (choose || file == null)
        {
            var d = new SaveFileDialog { Filter = "Structural project|*.mstruct", DefaultExt = ".mstruct" };
            if (d.ShowDialog(this) != true)
                return false;
            file = d.FileName;
        }
        ProjectFile.Save(file, work.Model);
        path = file;
        saved = work.Model;
        UpdateTitle();
        File.Delete(Recovery);
        return true;
    }
    void UpdateTitle() => Title = "mStructural    /    " + (Path.GetFileName(path) ?? "Untitled") + (saved != work.Model ? " *" : "") + "     •     Space truss";
    void Edit(Action edit)
    {
        edit();
        run?.Cancel();
        Refresh();
        if (!UiTestHarness.Active)
            ProjectFile.Save(Recovery, work.Model);
    }
    void AddJoint()
    {
        var m = work.Model;
        var j = new Joint(m.Joints.Select(a => a.Id).DefaultIfEmpty().Max() + 1, 0, 0, 0);
        Edit(() => work.Edit(m with { Joints = m.Joints.Add(j) }));
        Select(j);
    }
    void AddBar()
    {
        var m = work.Model;
        foreach (var i in m.Joints)
        foreach (var j in m.Joints)
            if (i.Id < j.Id && (i.X, i.Y, i.Z) != (j.X, j.Y, j.Z) && !m.Bars.Any(b => (b.I, b.J) == (i.Id, j.Id) || (b.J, b.I) == (i.Id, j.Id)))
            {
                var b = new Bar(m.Bars.Select(a => a.Id).DefaultIfEmpty().Max() + 1, i.Id, j.Id);
                Edit(() => work.Edit(m with { Bars = m.Bars.Add(b) }));
                Select(b);
                return;
            }
        throw new InvalidOperationException("Create two distinct, unconnected joints first.");
    }
    void Delete()
    {
        var m = work.Model;
        if (selected is Joint j)
            Edit(() => work.Edit(m with { Joints = m.Joints.Remove(j) }));
        if (selected is Bar b)
            Edit(() => work.Edit(m with { Bars = m.Bars.Remove(b) }));
    }
    void Refresh()
    {
        UpdateTitle();
        tree.Items.Clear();
        var m = work.Model;
        void Branch(string title, IEnumerable<object> list)
        {
            var node = new TreeViewItem { Header = title, IsExpanded = true };
            foreach (var a in list)
                node.Items.Add(new TreeViewItem { Header = a is Joint j ? $"Joint   {j.Id}" : $"B{((Bar)a).Id}     {((Bar)a).I} → {((Bar)a).J}", Tag = a });
            tree.Items.Add(node);
        }
        foreach (var branch in ModelExplorerViewModel.Branches(m))
        {
            Branch(branch.Title, branch.Items);
        }
        Select(m.Joints.LastOrDefault());
        vm.Status = $"  {m.Joints.Length} joints     /     {m.Bars.Length} bars             m   ·   N   ·   Pa              Drag to orbit    ·    Shift + drag to pan    ·    Wheel to zoom";
        vm.Report = "Ready    /    Linear elastic truss     •     Select a joint or bar to edit its properties.";
    }
    void Select(object? obj)
    {
        selected = obj;
        view.Selected = obj;
        view.InvalidateVisual();
        fields.Children.Clear();
        if (obj == null)
            return;
        foreach (TreeViewItem branch in tree.Items)
        foreach (TreeViewItem child in branch.Items)
        if (Equals(child.Tag, obj) && !child.IsSelected)
        {
            child.IsSelected = true;
            return;
        }
        var m = work.Model;
        var form = PropertiesViewModel.Truss(obj);
        PropertyEditor.Render(fields, form, () => Guard(() =>
        {
            var update = form.TrussCommand(m, obj);
            Edit(() => work.Execute(update.Command));
            Select(update.Selection);
        }), compact: true);
    }
    async void Analyze()
    {
        if (run != null)
            return;
        using var source = new CancellationTokenSource();
        run = source;
        vm.Report = "Solving…";
        try
        {
            await work.Run(source.Token);
            ShowResult();
        }
        catch (OperationCanceledException) { vm.Report = "Analysis cancelled."; }
        catch (Exception e)
        {
            vm.Report = e.Message;
            log.LogError(e, "Analysis failed");
        }
        finally
        {
            run = null;
            view.InvalidateVisual();
        }
    }
    void ShowResult()
    {
        if (work.Output is not { } r)
            return;
        view.InvalidateVisual();
        vm.Display(work.Model, r);
    }
}
