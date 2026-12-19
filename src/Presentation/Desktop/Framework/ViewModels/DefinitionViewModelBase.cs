using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Edits one definition. A new name moves every reference to it in the same step.</summary>
internal abstract class DefinitionViewModelBase : DialogViewModelBase
{
    private readonly DefinitionKind kind;
    private readonly string? original;
    private readonly HashSet<string> taken;

    protected DefinitionViewModelBase(FormContext context, DefinitionKind kind, string? original, string? source, string fallback,
        IEnumerable<string> names) : base(context)
    {
        this.kind = kind;
        this.original = original;
        taken = names.Where(n => n != original).ToHashSet(StringComparer.Ordinal);
        Name = Add(new TextField("Name", original ?? Unique(source ?? fallback)));
    }

    public TextField Name { get; }
    public override string? Blocked => base.Blocked ?? (string.IsNullOrWhiteSpace(Name.Text) ? "Enter a name."
        : taken.Contains(NewName) ? $"{NewName} already exists." : Problem);

    /// <summary>A check on the whole draft, or null.</summary>
    protected virtual string? Problem => null;
    protected string NewName => Name.Text.Trim();
    protected abstract IModelCommand Define();

    protected override ImmutableArray<IModelCommand> Commands() =>
        original != null && original != NewName ? [new RenameDefinition(kind, original, NewName), Define()] : [Define()];

    private string Unique(string name)
    {
        if (!taken.Contains(name)) return name;
        int i = 2;
        while (taken.Contains($"{name}-{i}")) i++;
        return $"{name}-{i}";
    }

    protected static string? ColorOf(TextField field) => string.IsNullOrWhiteSpace(field.Text) ? null : field.Text.Trim();
}
