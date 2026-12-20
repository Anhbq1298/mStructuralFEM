using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Section, insertion, end fixity and stiffness factors of one frame.</summary>
internal sealed class FramePropertiesViewModel : PropertyFormViewModel
{
    private static readonly string[] Cardinals = ["Bottom left", "Bottom center", "Bottom right", "Middle left", "Middle center",
        "Middle right", "Top left", "Top center", "Top right", "Centroid", "Shear center"];

    private readonly FrameObject frame;
    private readonly StationFields stations;

    public FramePropertiesViewModel(FormContext context, FrameObject frame) : base(context, $"{frame.Label}   /   {context.Model.Definitions.NameOf(frame.Story)}")
    {
        this.frame = frame;
        var settings = FrameSettings.Of(frame);
        var f = frame.Factors ?? new FrameFactors();
        Section = Add(new ChoiceField("Frame section", DefinitionOptions.FrameSections(context.Model), frame.Section));
        Role = Add(new ChoiceField("Design role", [new("Automatic", ChoiceField.None), .. EnumOptions.Of<FrameRole>()], frame.RoleOverride is { } role ? role : ChoiceField.None));
        Cardinal = Add(new ChoiceField("Insertion point", [.. Cardinals.Select((name, i) => new Option($"{i + 1} {name}", i + 1))], settings.CardinalPoint));
        Angle = Add(new NumericField("Axis angle", Dimension.Rotation, context.Units, initial: f.Angle));
        OffsetI = Length("End offset at I", settings.Offsets.I);
        OffsetJ = Length("End offset at J", settings.Offsets.J);
        Rigid = Add(new NumericField("Rigid zone factor", Dimension.None, context.Units, NumericField.Fraction, initial: settings.Offsets.RigidZoneFactor));
        stations = new(context.Units);
        StationMode = Add(stations.Mode);
        Stations = Add(stations.Count);
        stations.Mode.Load([StationFields.ModeOf(frame)], false);
        stations.Count.Load([StationFields.CountOf(frame)], false);
        EndI = End("I", settings.Releases.I);
        EndJ = End("J", settings.Releases.J);
        Factors = [Factor("Axial A", f.Axial), Factor("Torsion J", f.Torsion), Factor("Bending I22", f.Iy), Factor("Bending I33", f.Iz), Factor("Shear As2", f.ShearY), Factor("Shear As3", f.ShearZ)];
        const string note = "Blank is fixed. Zero is free. A positive number is a spring.";
        Groups =
        [
            new("Section", [Section, Role]), new("Position", [Cardinal, Angle, OffsetI, OffsetJ, Rigid]), new("Output", [StationMode, Stations], StationFields.Note),
            new("End fixity at I", EndI, note), new("End fixity at J", EndJ, note), new("Stiffness factors", Factors)
        ];
    }

    public ChoiceField Section { get; }
    public ChoiceField Role { get; }
    public ChoiceField Cardinal { get; }
    public NumericField Angle { get; }
    public NumericField OffsetI { get; }
    public NumericField OffsetJ { get; }
    public NumericField Rigid { get; }
    public ChoiceField StationMode { get; }
    public NumericField Stations { get; }
    public NumericField[] EndI { get; }
    public NumericField[] EndJ { get; }
    /// <summary>Axial, torsion, I22, I33, As2 and As3.</summary>
    public NumericField[] Factors { get; }

    public override string? Blocked => base.Blocked ?? stations.Error;

    private NumericField[] End(string end, EndFixity fixity) => [.. new[] { "P", "V2", "V3", "T", "M2", "M3" }.Zip(fixity.Components(), (name, k) =>
        Add(new NumericField($"{name} at {end}", name[0] is 'P' or 'V' ? Dimension.LineLoad : Dimension.Moment, Context.Units, NumericField.Nonnegative, true, k)))];

    private static EndFixity Read(NumericField[] f) => new(f[0].Value, f[1].Value, f[2].Value, f[3].Value, f[4].Value, f[5].Value);

    protected override ImmutableArray<IModelCommand> Commands()
    {
        var commands = ImmutableArray.CreateBuilder<IModelCommand>();
        if (Section.IsEdited) commands.Add(new AssignSection(frame.Id, Section.Get<FrameSectionId>()));
        var own = FrameSettings.Of(frame);
        var settings = new FrameAssignments(new(Read(EndI), Read(EndJ)), new(OffsetI.Value!.Value, OffsetJ.Value!.Value, Rigid.Value!.Value),
            Cardinal.Get<int>(), stations.For(own.Stations));
        if (settings != own) commands.Add(new AssignFrameSettings(frame.Id, settings));
        var k = Factors.Select(x => x.Value!.Value).ToArray();
        if (Factors.Append(Angle).Any(x => x.IsEdited)) commands.Add(new AssignModifiers(frame.Id, new(k[0], k[1], k[2], k[3], k[4], k[5], Angle.Value!.Value)));
        if (Role.IsEdited) commands.Add(new AssignRole(frame.Id, Role.Value is FrameRole role ? role : null));
        return commands.ToImmutable();
    }
}
