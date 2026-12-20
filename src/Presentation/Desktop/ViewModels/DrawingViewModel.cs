using CommunityToolkit.Mvvm.ComponentModel;
using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>The plan drawing tool, its level and snap, and the first point of a two-point tool.</summary>
internal sealed class DrawingViewModel(DocumentViewModel document, OperationViewModel operation) : ObservableObject
{
    private StoryDefinition[] stories = [];
    private int tool;
    private int level;
    private double snap = 1;
    private bool singleLevel = document.IsImported;

    public event Action? ToolChanged;
    public IReadOnlyList<string> Tools { get; } = ["Select", "Point", "Frame", "Column", "Floor", "Wall"];
    public IReadOnlyList<double> Snaps { get; } = [.05, .1, .25, .5, 1, 2, 5];
    public string[] Levels { get; private set; } = [];
    public bool HasLevels => Levels.Length > 0;
    public bool CanDraw => document.CanEdit;

    public void PermissionsChanged()
    {
        if (document.Session.Locked || document.NeedsRefresh || document.IsImported || operation.IsBusy && operation.CanInspect) Stop();
        OnPropertyChanged(nameof(CanDraw));
    }
    public bool IsActive => tool > 0;
    public bool NeedsTwoPoints => Tools[tool] is "Frame" or "Floor" or "Wall";
    public bool IsRectangle => Tools[tool] == "Floor";
    public V3? First { get; private set; }

    public int ToolIndex
    {
        get => tool;
        set
        {
            if (value < 0 || value >= Tools.Count || value > 0 && !CanDraw) return;
            First = null;
            bool changed = tool != value;
            tool = value;
            Announce();
            if (!changed) return;
            operation.Status = Hint;
            ToolChanged?.Invoke();
        }
    }

    public int LevelIndex
    {
        get => level;
        set
        {
            if (value < 0 || value >= stories.Length) return;
            First = null;
            level = value;
            Announce();
        }
    }

    public double Snap
    {
        get => snap;
        set
        {
            First = null;
            snap = value;
            Announce();
        }
    }

    /// <summary>Plan views show the active level only.</summary>
    public bool SingleLevel
    {
        get => singleLevel;
        set
        {
            singleLevel = value;
            Announce();
        }
    }

    public StoryId? ShownLevel => singleLevel && HasLevels ? stories[level].Id : null;

    public string Hint => Tools[tool] switch
    {
        "Frame" => "Click two grid intersections to draw a frame. Existing joints at those coordinates are reused.",
        "Point" => "Click the grid to place a point at the active level.",
        "Column" => "Click to draw a column from the active level up one story.",
        "Floor" => "Click two opposite corners of a rectangular floor.",
        "Wall" => "Click the start and end of a wall. It extends up one story.",
        _ => "Drag right to enclose, left to cross. Shift-drag pans. Middle-drag orbits in 3D."
    };

    public void Stop()
    {
        if (IsActive) ToolIndex = 0;
    }

    /// <summary>Follows the story table and keeps the active story when it still exists.</summary>
    public void Refresh()
    {
        var d = document.Model.Definitions;
        var active = stories.Length == 0 ? (StoryId?)null : stories[level].Id;
        stories = [.. d.Stories.OrderBy(s => s.Elevation)];
        string[] shown = [.. stories.Select(s => $"{d.NameOf(s.Id)}   {s.Elevation:G6} m")];
        int index = active is { } id ? Array.FindIndex(stories, s => s.Id == id) : document.IsImported && stories.Length > 1 ? 1 : 0;
        First = null;
        if (!shown.SequenceEqual(Levels))
        {
            Levels = shown;
            OnPropertyChanged(nameof(Levels));
            OnPropertyChanged(nameof(HasLevels));
        }
        level = Math.Max(0, index);
        Announce();
    }

    /// <summary>Takes a point of the plan. The second point of a two-point tool completes the object.</summary>
    public Task Pick(V3 xy)
    {
        if (!CanDraw || !IsActive || !HasLevels) return Task.CompletedTask;
        if (NeedsTwoPoints && First == null)
        {
            First = xy;
            operation.Status = $"Start ({xy.X:G6}, {xy.Y:G6}) m. Click the second point or press Esc to cancel.";
            OnPropertyChanged(nameof(First));
            return Task.CompletedTask;
        }
        var first = First ?? xy;
        First = null;
        OnPropertyChanged(nameof(First));
        string name = Tools[tool];
        var story = stories[level].Id;
        return document.Submit((model, token) => PlanDrawing.Create(model, name, story, first, xy, token));
    }

    private void Announce()
    {
        OnPropertyChanged(nameof(ToolIndex));
        OnPropertyChanged(nameof(LevelIndex));
        OnPropertyChanged(nameof(Snap));
        OnPropertyChanged(nameof(SingleLevel));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(First));
    }
}
