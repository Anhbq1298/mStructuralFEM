using Structural.Application.Commands;
using Structural.Application.Queries;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor
{
    private readonly UnitDisplayService units = new();
    private FormContext forms = null!;
    private DialogService dialogs = null!;
    private Button lockKey = null!;

    private void ConfigureForms(IReadOnlyDictionary<string, MenuItem> roots)
    {
        Resources["Problem"] = new SolidColorBrush(viewport.Dark ? Color.FromRgb(0xFF, 0x9C, 0x9C) : Color.FromRgb(0xB4, 0x23, 0x23));
        forms = new(session, viewport.Selection, units, Submit);
        dialogs = new(this, forms, () => Resources);
        foreach (var form in FormRegistry.All)
        {
            var path = form.Menu.Split('/');
            var parent = roots[path[0]];
            foreach (var part in path.Skip(1))
            {
                var next = parent.Items.OfType<MenuItem>().FirstOrDefault(i => Equals(i.Header, part));
                if (next == null) parent.Items.Add(next = new MenuItem { Header = part });
                parent = next;
            }
            var entry = new MenuItem { Header = form.Title + "...", InputGestureText = form.Shortcut };
            entry.Click += (_, _) => Guard(() => dialogs.Open(form));
            parent.Items.Add(entry);
        }
        void Choose(string title, Func<IEnumerable<ObjectId>> ids)
        {
            var entry = new MenuItem { Header = title };
            entry.Click += (_, _) => Guard(() => viewport.Selection.Set(ids()));
            roots["Select"].Items.Add(entry);
        }
        Choose("All", () => session.Document.Objects().Select(o => o.Id));
        Choose("Clear Selection", () => []);
        Choose("Extend Down the Stack", () => viewport.Selection.Ids.SelectMany(id => ObjectStack.Below(session.Document, id).Prepend(id)));
        viewport.Selection.Changed += ShowSelectionCount;
        lockKey = Tool(AnalysisTools, "Unlock", () =>
        {
            session.Unlock();
            Status.Text = "Unlocked. The results stay until the next edit, which makes them stale.";
        }, "\uE72E");
        session.LockChanged += () => Dispatcher.Invoke(ShowLock);
        ShowLock();
    }

    private void ShowLock()
    {
        lockKey.Visibility = session.Locked ? Visibility.Visible : Visibility.Collapsed;
        lockKey.ToolTip = "The model is locked by its results. Unlock it to edit.";
        Fields.IsEnabled = !locked && !session.Locked;
    }

    private void ShowSelectionCount()
    {
        int count = viewport.Selection.Ids.Length;
        if (count > 1) Status.Text = $"{count} objects selected. Ctrl-click adds or removes one. Ctrl-drag selects with a window.";
    }

    /// <summary>Runs edits from a form off the UI thread, keeps the selection and returns the error.</summary>
    private async Task<string?> Submit(ImmutableArray<IModelCommand> batch)
    {
        if (operation != null) return "Wait until the current operation ends.";
        string? error = null;
        await Busy(async token =>
        {
            try
            {
                await Task.Run(() => api.Execute(batch, token), token);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                error = failure.Message;
                throw;
            }
            await RefreshAsync(selection?.Id, CancellationToken.None);
        });
        return error;
    }

    /// <summary>Deletes every selected object in one step. Joints go last.</summary>
    private void DeleteSelection()
    {
        var chosen = viewport.Selection.Ids.ToHashSet();
        if (chosen.Count == 0) return;
        var points = session.Document.Points.Where(p => chosen.Contains(p.Id)).Select(p => p.Id).ToArray();
        _ = Commit([.. chosen.Except(points).Select(id => new DeleteMember(id)), .. points.Select(id => new DeletePoint(id))]);
    }

    private void RestoreSelection(ImmutableArray<ObjectId> before)
    {
        var rows = explorer.Rows.Select(r => r.Item.Id).ToHashSet();
        var kept = before.Where(rows.Contains).ToArray();
        if (kept.Length > 1) viewport.Selection.Set(kept);
    }
}
