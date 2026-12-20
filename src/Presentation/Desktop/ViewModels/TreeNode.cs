using CommunityToolkit.Mvvm.ComponentModel;
using Structural.Core.Diagnostics;

namespace Structural.Hosts.Desktop;

/// <summary>One line of the model tree. The key keeps it open when the tree is rebuilt. A target selects an object.</summary>
internal sealed class TreeNode(string key, string text, string? glyph = null, ObjectId? target = null) : ObservableObject
{
    private bool expanded;
    private bool selected;

    public string Key { get; } = key;
    public string Text { get; } = text;
    public string? Glyph { get; } = glyph;
    public ObjectId? Target { get; } = target;
    public IReadOnlyList<TreeNode> Children { get; init; } = [];

    public bool IsExpanded
    {
        get => expanded;
        set => SetProperty(ref expanded, value);
    }

    public bool IsSelected
    {
        get => selected;
        set => SetProperty(ref selected, value);
    }
}
