using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>One story, listed from the top. Own is null for a new story. Gap is the earlier height to the story below.</summary>
internal sealed record StoryRow(StoryDefinition? Own, double Gap, TextField Name, NumericField Height, FlagField Master, ChoiceField Similar)
{
    public string NewName => Name.Text.Trim();
}
