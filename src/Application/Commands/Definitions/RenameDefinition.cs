using Structural.Core.Domain;

namespace Structural.Application.Commands;

/// <summary>Changes the displayed name of a definition. Its key and everything that refers to it stay as they are.</summary>
public sealed record RenameDefinition(DefinitionKind Kind, string Key, string To) : DefinitionCommand
{
    public override string Name => nameof(RenameDefinition);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var s = d.Definitions;
        if (string.IsNullOrWhiteSpace(To)) throw new InvalidDataException("Enter a name.");
        if (!s.Keys(Kind).Contains(Key)) throw new InvalidDataException($"Unknown {Kind} {Key}.");
        if (s.KeyOf(Kind, To) is { } other && other != Key) throw new InvalidDataException($"{Kind} {To} already exists.");
        var names = Without(s.Names, Kind, Key);
        if (To != Key) names = names.IsDefault ? [new(Kind, Key, To)] : names.Add(new(Kind, Key, To));
        return d with { Definitions = s with { Names = names } };
    }
}
