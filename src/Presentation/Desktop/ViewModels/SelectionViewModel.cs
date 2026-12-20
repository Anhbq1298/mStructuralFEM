using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Structural.Application.Commands;
using Structural.Application.Queries;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;

namespace Structural.Hosts.Desktop;

/// <summary>The object shown in the properties, and commands on all selected objects.</summary>
internal sealed class SelectionViewModel : ObservableObject, IDisposable
{
    private readonly DocumentViewModel document;
    private readonly OperationViewModel operation;
    private readonly FormContext context;
    private readonly SelectionService service;
    private IStructuralObject? current;

    public SelectionViewModel(DocumentViewModel document, OperationViewModel operation, FormContext context)
    {
        this.document = document;
        this.operation = operation;
        this.context = context;
        service = context.Selection;
        DeleteCommand = new AsyncRelayCommand(Delete, () => operation.IsIdle && context.LockReason == null && !service.Ids.IsEmpty);
        AllCommand = new RelayCommand(() => service.Set(document.Model.Objects().Select(o => o.Id)));
        ClearCommand = new RelayCommand(() => service.Set([]));
        StackCommand = new RelayCommand(() => service.Set(service.Ids.SelectMany(id => ObjectStack.Below(document.Model, id).Prepend(id))));
        operation.Changed += DeleteCommand.NotifyCanExecuteChanged;
        context.LockChanged += DeleteCommand.NotifyCanExecuteChanged;
        service.Changed += ShowSelection;
    }

    public IAsyncRelayCommand DeleteCommand { get; }
    public IRelayCommand AllCommand { get; }
    public IRelayCommand ClearCommand { get; }
    public IRelayCommand StackCommand { get; }

    /// <summary>The inspected object. It may differ from the selected objects, which DeleteCommand acts on.</summary>
    public IStructuralObject? Current
    {
        get => current;
        set
        {
            current = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsFrame));
        }
    }

    public bool IsFrame => current is FrameObject;

    /// <summary>Keeps surviving picks in order after the model was replaced.</summary>
    public void Restore(IReadOnlyCollection<ObjectId> before)
    {
        var present = document.Model.Objects().Select(o => o.Id).ToHashSet();
        service.Set(before.Where(present.Contains));
    }

    /// <summary>Deletes every selected object in one step. Joints go last.</summary>
    private Task Delete()
    {
        var chosen = service.Ids.ToHashSet();
        var points = document.Model.Points.Where(p => chosen.Contains(p.Id)).Select(p => p.Id).ToArray();
        return document.Submit([.. chosen.Except(points).Select(id => new DeleteMember(id)), .. points.Select(id => new DeletePoint(id))]);
    }

    public void Dispose()
    {
        operation.Changed -= DeleteCommand.NotifyCanExecuteChanged;
        context.LockChanged -= DeleteCommand.NotifyCanExecuteChanged;
        service.Changed -= ShowSelection;
    }

    private void ShowSelection()
    {
        DeleteCommand.NotifyCanExecuteChanged();
        if (service.Ids.Length > 1) operation.Status = $"{service.Ids.Length} objects selected. Ctrl-click adds or removes one. Ctrl-drag selects with a window.";
    }
}
