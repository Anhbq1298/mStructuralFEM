using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>Draws one object from typed values instead of clicks on the plan.</summary>
internal abstract class DrawFormViewModel : PropertyFormViewModel
{
    protected DrawFormViewModel(FormContext context, string kind) : base(context, $"New {kind.ToLowerInvariant()}")
    {
        var d = context.Model.Definitions;
        Label = Add(new TextField("Label"));
        Story = Add(new ChoiceField("Story", [.. d.Stories.Select(s => new Option(d.NameOf(s.Id), s.Id))], d.Stories[0].Id));
    }

    public TextField Label { get; }
    public ChoiceField Story { get; }
    protected ObjectId NewId { get; } = ObjectId.New();
    public override string ApplyText => "Draw";
    public virtual string Hint => "Enter a label, choose a story and apply the global coordinates. Esc cancels drawing.";
    public override string? Blocked => base.Blocked ?? (string.IsNullOrWhiteSpace(Label.Text) ? "Enter a label." : null);
}
