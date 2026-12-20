namespace Structural.Hosts.Desktop;

/// <summary>A form in the property panel. It shares draft, validation and lock rules with the dialogs.</summary>
internal abstract class PropertyFormViewModel(FormContext context, string title) : DialogViewModelBase(context)
{
    public string Title { get; } = title;
    public IReadOnlyList<FieldGroup> Groups { get; protected init; } = [];
    public bool IsEditable => Context.LockReason == null;
    public virtual string ApplyText => "Apply changes";
    public override string Help => "";

    protected override void Update()
    {
        base.Update();
        OnPropertyChanged(nameof(IsEditable));
    }

    protected NumericField Length(string label, double value) => Add(new NumericField(label, Dimension.Distance, Context.Units, initial: value));

    protected NumericField Factor(string label, double value) => Add(new NumericField(label, Dimension.None, Context.Units, NumericField.Positive, initial: value));
}
