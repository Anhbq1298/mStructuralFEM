using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Draws a frame, floor or wall between existing joints. The joints come from the lists or from clicks in the view.</summary>
internal sealed class DrawMemberViewModel : DrawFormViewModel
{
    private readonly string kind;
    private readonly List<ObjectId> picked = [];

    public DrawMemberViewModel(FormContext context, string kind) : base(context, kind)
    {
        this.kind = kind;
        var model = context.Model;
        Option[] joints = [.. model.Points.Select(p => new Option($"{p.Label} \u00B7 {model.Definitions.NameOf(p.Story)}", p.Id))];
        Corners = [.. (kind == "Frame" ? new[] { "I", "J" } : ["I", "J", "K", "L"]).Select(name =>
            Add(new ChoiceField("Point " + name, name == "L" ? [new("Triangle", ChoiceField.None), .. joints] : joints, name == "L" ? ChoiceField.None : null)))];
        var sections = kind == "Frame" ? DefinitionOptions.FrameSections(model) : DefinitionOptions.ShellSections(model, kind == "Wall");
        Section = Add(new ChoiceField(kind == "Frame" ? "Frame section" : "Shell section", sections, sections.Count == 0 ? null : sections[0].Value));
        Groups = [new("Object", [Label, Story]), new("Points", Corners), new("Section", [Section])];
    }

    /// <summary>Joints clicked in the view, in order.</summary>
    public IReadOnlyList<ObjectId> Picked => picked;
    public event Action? PicksChanged;
    public ChoiceField[] Corners { get; }
    public ChoiceField Section { get; }
    public override string Hint => "Pick points in order in the view or choose them in Properties. Enter a label and story before applying.";
    public override string? Blocked => base.Blocked ?? (Corners.Any(c => c.Value == null) ? "Choose every point." : null);

    /// <summary>Puts a clicked joint in the next field and returns what to do next.</summary>
    public string Pick(ObjectId id)
    {
        if (picked.Count == Corners.Length)
        {
            picked.Clear();
            if (Corners.Length == 4) Corners[3].Selected = Corners[3].Options[0];
        }
        if (picked.Contains(id)) return "Pick a different point.";
        var corner = Corners[picked.Count];
        corner.Selected = corner.Options.Single(o => Equals(o.Value, id));
        picked.Add(id);
        PicksChanged?.Invoke();
        return $"Picked {picked.Count} of {Corners.Length} points. Check the story and label before applying.";
    }

    protected override ImmutableArray<IModelCommand> Commands()
    {
        string label = Label.Text.Trim();
        var story = Story.Get<StoryId>();
        ImmutableArray<ObjectId> ids = [.. Corners.Select(c => c.Value).OfType<ObjectId>()];
        if (kind == "Frame") return [new DrawFrame(new(NewId, label, story, ids[0], ids[1], Section.Get<FrameSectionId>()))];
        var section = Section.Get<ShellSectionId>();
        return kind == "Wall" ? [new DrawWall(AreaObject.Wall(NewId, label, story, ids, section))] : [new DrawFloor(AreaObject.Floor(NewId, label, story, ids, section))];
    }
}
