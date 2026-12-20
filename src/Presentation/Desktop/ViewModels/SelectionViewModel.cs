using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Structural.Application.Commands;
using Structural.Application.Queries;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;

namespace Structural.Hosts.Desktop;

/// <summary>The object shown in the properties, and commands on all selected objects.</summary>
internal sealed class SelectionViewModel : ObservableObject
{
    private readonly DocumentViewModel document;
    private readonly OperationViewModel operation;
    private readonly SelectionService service;
    private IStructuralObject? current;

    public SelectionViewModel(DocumentViewModel document, OperationViewModel operation, SelectionService service)
    {
        this.document = document;
        this.operation = operation;
        this.service = service;
        DeleteCommand = new AsyncRelayCommand(Delete, () => operation.IsIdle && Current != null && !document.IsImported);
        AllCommand = new RelayCommand(() => service.Set(document.Model.Objects().Select(o => o.Id)));
        ClearCommand = new RelayCommand(() => service.Set([]));
        StackCommand = new RelayCommand(() => service.Set(service.Ids.SelectMany(id => ObjectStack.Below(document.Model, id).Prepend(id))));
        operation.Changed += DeleteCommand.NotifyCanExecuteChanged;
        service.Changed += ShowCount;
    }

    public IAsyncRelayCommand DeleteCommand { get; }
    public IRelayCommand AllCommand { get; }
    public IRelayCommand ClearCommand { get; }
    public IRelayCommand StackCommand { get; }

    public IStructuralObject? Current
    {
        get => current;
        set
        {
            current = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsFrame));
            DeleteCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsFrame => current is FrameObject;

    /// <summary>Puts a selection of several objects back after the model was replaced.</summary>
    public void Restore(IReadOnlyCollection<ObjectId> before)
    {
        var present = document.Model.Objects().Select(o => o.Id).ToHashSet();
        var kept = before.Where(present.Contains).ToArray();
        if (kept.Length > 1) service.Set(kept);
    }

    /// <summary>Deletes every selected object in one step. Joints go last.</summary>
    private Task Delete()
    {
        var chosen = service.Ids.ToHashSet();
        if (chosen.Count == 0) return Task.CompletedTask;
        var points = document.Model.Points.Where(p => chosen.Contains(p.Id)).Select(p => p.Id).ToArray();
        return document.Submit([.. chosen.Except(points).Select(id => new DeleteMember(id)), .. points.Select(id => new DeletePoint(id))]);
    }

    private void ShowCount()
    {
        if (service.Ids.Length > 1) operation.Status = $"{service.Ids.Length} objects selected. Ctrl-click adds or removes one. Ctrl-drag selects with a window.";
    }
}
