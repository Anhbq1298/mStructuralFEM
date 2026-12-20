using CommunityToolkit.Mvvm.Input;
using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Lists the definitions of one kind. Add, copy and modify open the editor. Delete needs a second press.</summary>
internal sealed class DefinitionManagerViewModel : DialogViewModelBase
{
    private readonly DefinitionFamily family;
    private DefinitionRow? selected;
    private string search = "";
    private string? confirming;

    public DefinitionManagerViewModel(FormContext context, DefinitionFamily family) : base(context)
    {
        this.family = family;
        AddCommand = new RelayCommand(() => Edit(null, null), () => Context.LockReason == null);
        CopyCommand = new RelayCommand(() => Edit(null, Selected!.Key), () => Selected != null && Context.LockReason == null);
        ModifyCommand = new RelayCommand(() => Edit(Selected!.Key, Selected.Key), () => Selected != null);
        DeleteCommand = new AsyncRelayCommand(Delete, () => Selected != null && Context.LockReason == null);
        Refresh();
    }

    public override bool HasDraft => false;
    public override string Help => family.Help + " Add Copy starts from the chosen item. Delete refuses an item that is in use and names what uses it.";
    public DefinitionRow[] Rows { get; private set; } = [];
    public IRelayCommand AddCommand { get; }
    public IRelayCommand CopyCommand { get; }
    public IRelayCommand ModifyCommand { get; }
    public IAsyncRelayCommand DeleteCommand { get; }

    public DefinitionRow? Selected
    {
        get => selected;
        set
        {
            if (!SetProperty(ref selected, value)) return;
            confirming = null;
            CopyCommand.NotifyCanExecuteChanged();
            ModifyCommand.NotifyCanExecuteChanged();
            DeleteCommand.NotifyCanExecuteChanged();
        }
    }

    public string Search
    {
        get => search;
        set
        {
            if (SetProperty(ref search, value)) Refresh();
        }
    }

    protected override ImmutableArray<IModelCommand> Commands() => [];

    protected override void Update()
    {
        base.Update();
        AddCommand.NotifyCanExecuteChanged();
        CopyCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    protected override void UnitsRefreshed() => Refresh();

    public void Refresh(string? select = null)
    {
        select ??= Selected?.Key;
        Rows = [.. family.Rows(Context).Where(r => r.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase) ||
            r.Detail.Contains(Search, StringComparison.CurrentCultureIgnoreCase))];
        OnPropertyChanged(nameof(Rows));
        Selected = Rows.FirstOrDefault(r => r.Key == select) ?? Rows.FirstOrDefault();
    }

    private void Edit(string? key, string? source)
    {
        if (family.Refuse(Context.Model, source) is { } reason)
        {
            Say(reason, true);
            return;
        }
        Say("");
        var before = family.Rows(Context).Select(r => r.Key).ToHashSet();
        Show(new(family.Kind, key, source));
        Refresh(family.Rows(Context).Select(r => r.Key).FirstOrDefault(n => !before.Contains(n)));
    }

    private async Task Delete()
    {
        string key = Selected!.Key;
        string name = Selected.Name;
        var used = DefinitionUsage.Find(Context.Model, family.Kind, key);
        if (used.Length > 0)
        {
            Say($"{name} is used by {used.Length}: {string.Join(", ", used.Take(6).Select(u => u.Label))}{(used.Length > 6 ? "..." : "")}. Replace it there first.", true);
            return;
        }
        if (confirming != key)
        {
            confirming = key;
            Say($"{name} is not used. Press Delete again to remove it.");
            return;
        }
        confirming = null;
        if (await Context.Submit([new DeleteDefinition(family.Kind, key)]) is { } error) Say(error, true);
        else
        {
            Say($"Deleted {name}.");
            Refresh();
        }
    }
}
