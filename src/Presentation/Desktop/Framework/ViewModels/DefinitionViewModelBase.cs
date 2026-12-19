using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Edits one definition by its key. A new name changes what is shown and leaves every reference alone.</summary>
internal abstract class DefinitionViewModelBase : DialogViewModelBase
{
    private readonly DefinitionKind kind;
    private readonly string? original;
    private readonly HashSet<string> taken;

    protected DefinitionViewModelBase(FormContext context, DefinitionKind kind, string? original, string? source, string fallback) : base(context)
    {
        this.kind = kind;
        this.original = original;
        var d = context.Model.Definitions;
        taken = d.Keys(kind).Where(k => k != original).Select(k => d.NameOf(kind, k)).ToHashSet(StringComparer.Ordinal);
        Name = Add(new TextField("Name", original != null ? d.NameOf(kind, original) : Unique(source != null ? d.NameOf(kind, source) : fallback)));
    }

    public TextField Name { get; }
    public override string? Blocked => base.Blocked ?? (string.IsNullOrWhiteSpace(Name.Text) ? "Enter a name."
        : taken.Contains(NewName) ? $"{NewName} already exists." : Problem);

    /// <summary>A check on the whole draft, or null.</summary>
    protected virtual string? Problem => null;
    private string NewName => Name.Text.Trim();

    /// <summary>The key of the edited definition, or a free key for a new one.</summary>
    protected string Key => original ?? Context.Model.Definitions.NewKey(kind, NewName);
    protected abstract IModelCommand Define();

    protected override ImmutableArray<IModelCommand> Commands() =>
        Key == NewName && original == null || original != null && Context.Model.Definitions.NameOf(kind, original) == NewName
            ? [Define()] : [Define(), new RenameDefinition(kind, Key, NewName)];

    private string Unique(string name)
    {
        if (!taken.Contains(name)) return name;
        int i = 2;
        while (taken.Contains($"{name}-{i}")) i++;
        return $"{name}-{i}";
    }

    protected static string? ColorOf(TextField field) => string.IsNullOrWhiteSpace(field.Text) ? null : field.Text.Trim();
}
