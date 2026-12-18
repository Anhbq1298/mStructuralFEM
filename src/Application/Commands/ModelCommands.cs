using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public interface IModelCommand<TDocument>
{
    string Name { get; }
    ValidationResult Validate(TDocument document, CancellationToken token = default);
    TDocument Apply(TDocument document, CancellationToken token = default);
}

public interface IModelCommand : IModelCommand<PhysicalModel>;

public abstract record ModelCommand : IModelCommand
{
    public abstract ObjectId Target { get; }
    public abstract string Name { get; }
    protected abstract PhysicalModel Change(PhysicalModel document);

    protected T Find<T>(ImmutableArray<T> items) where T : StructuralObject =>
        items.FirstOrDefault(item => item.Id == Target) ?? throw new InvalidDataException($"Missing {typeof(T).Name}.");

    internal (PhysicalModel Candidate, ValidationResult Validation) Prepare(PhysicalModel document, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            if (document.Imported != null)
            {
                throw new InvalidDataException("Imported topology is locked. Regenerate the source preparation.");
            }
            var candidate = Change(document);
            var validation = candidate.Validate(token);
            return (candidate, validation);
        }
        catch (InvalidDataException error)
        {
            var location = new ObjectRef("Command", Name, Id: Target);
            return (document, new([new("MS1300", Severity.Error, location, error.Message)]));
        }
    }

    public ValidationResult Validate(PhysicalModel document, CancellationToken token = default) =>
        Prepare(document, token).Validation;

    public PhysicalModel Apply(PhysicalModel document, CancellationToken token = default)
    {
        var (candidate, validation) = Prepare(document, token);
        validation.ThrowIfInvalid();
        return candidate with { Version = DocVersion.New() };
    }
}

public sealed record AddPoint(PointObject Point) : ModelCommand
{
    public override ObjectId Target => Point.Id;
    public override string Name => nameof(AddPoint);
    protected override PhysicalModel Change(PhysicalModel d) => d with { Points = d.Points.Add(Point) };
}

public sealed record MovePoint(ObjectId Point, V3 Position, Restraint? Restraints = null) : ModelCommand
{
    public override ObjectId Target => Point;
    public override string Name => nameof(MovePoint);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var point = Find(d.Points);
        var replacement = point with { Position = Position, Restraints = Restraints ?? point.Restraints };
        return d with { Points = d.Points.Replace(point, replacement) };
    }
}

public sealed record DeletePoint(ObjectId Point) : ModelCommand
{
    public override ObjectId Target => Point;
    public override string Name => nameof(DeletePoint);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (d.Frames.Any(f => f.I == Target || f.J == Target) || d.Areas.Any(a => a.Corners.Contains(Target)))
        {
            throw new InvalidDataException("Remove connected frames and areas before deleting this point.");
        }
        return d with { Points = d.Points.Remove(Find(d.Points)) };
    }
}

public sealed record DeleteMember(ObjectId Member) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(DeleteMember);
    protected override PhysicalModel Change(PhysicalModel d) => d.Frames.Any(f => f.Id == Target)
        ? d with { Frames = d.Frames.Remove(Find(d.Frames)) }
        : d with { Areas = d.Areas.Remove(Find(d.Areas)) };
}

public sealed record DrawFrame(FrameObject Frame) : ModelCommand
{
    public override ObjectId Target => Frame.Id;
    public override string Name => nameof(DrawFrame);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (d.Frames.Any(f => f.I == Frame.I && f.J == Frame.J || f.I == Frame.J && f.J == Frame.I))
        {
            throw new InvalidDataException("A frame already connects those endpoints.");
        }
        return d with { Frames = d.Frames.Add(Frame) };
    }
}

public abstract record FrameAssignment(ObjectId Member) : ModelCommand
{
    public override ObjectId Target => Member;
    protected abstract FrameObject Update(FrameObject frame);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var frame = Find(d.Frames);
        return d with { Frames = d.Frames.Replace(frame, Update(frame)) };
    }
}

public sealed record AssignSection(ObjectId Member, FrameSectionId Section) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignSection);
    protected override FrameObject Update(FrameObject frame) => frame with { Section = Section };
}

public sealed record AssignReleases(ObjectId Member, bool ReleaseI) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignReleases);
    protected override FrameObject Update(FrameObject frame)
    {
        if (frame.Assignments is not { } settings)
        {
            return frame with { Factors = (frame.Factors ?? new FrameFactors()) with { ReleaseI = ReleaseI } };
        }
        double? stiffness = ReleaseI ? 0 : null;
        var end = settings.Releases.I with { M2 = stiffness, M3 = stiffness };
        return frame with { Assignments = settings with { Releases = settings.Releases with { I = end } } };
    }
}

public sealed record AssignFrameSettings(ObjectId Member, FrameAssignments Settings) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignFrameSettings);
    protected override FrameObject Update(FrameObject frame) => frame with
    {
        Factors = frame.Factors is { } f ? f with { ReleaseI = false } : null,
        Assignments = Settings == new FrameAssignments() ? null : Settings
    };
}

public sealed record AssignModifiers(ObjectId Member, FrameFactors Factors) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignModifiers);
    protected override FrameObject Update(FrameObject frame) =>
        frame with { Factors = Factors with { ReleaseI = frame.Factors?.ReleaseI ?? false } };
}

public sealed record AssignRole(ObjectId Member, FrameRole? Role) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignRole);
    protected override FrameObject Update(FrameObject frame) => frame with { RoleOverride = Role };
}

public abstract record DrawArea : ModelCommand
{
    protected abstract AreaObject Area { get; }
    public override ObjectId Target => Area.Id;
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (!Area.Corners.IsDefault && d.Areas.Any(a => a.Corners.ToHashSet().SetEquals(Area.Corners)))
        {
            throw new InvalidDataException("An area already uses those corners.");
        }
        return d with { Areas = d.Areas.Add(Area) };
    }
}

public sealed record DrawFloor(FloorObject Floor) : DrawArea
{
    protected override AreaObject Area => Floor;
    public override string Name => nameof(DrawFloor);
}

public sealed record DrawWall(WallObject Wall) : DrawArea
{
    protected override AreaObject Area => Wall;
    public override string Name => nameof(DrawWall);
}

public sealed record AssignShellSection(ObjectId Member, ShellSectionId Section) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignShellSection);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var area = Find(d.Areas);
        return d with { Areas = d.Areas.Replace(area, area with { Section = Section }) };
    }
}

public sealed record AssignAreaBehavior(ObjectId Member, ShellSectionId Section, ShellModelingType? Behavior,
    string? Diaphragm) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignAreaBehavior);

    protected override PhysicalModel Change(PhysicalModel d)
    {
        var area = Find(d.Areas);
        var definitions = d.Definitions;
        var source = definitions.ShellSections.SingleOrDefault(s => s.Id == Section)
            ?? throw new InvalidDataException("Unknown shell section.");
        var id = Section;
        if (Behavior is { } behavior && source.Modeling != behavior)
        {
            id = new($"{Section.Value}-{behavior}");
            ShellSection derived = source switch
            {
                SlabSection slab => slab with { Id = id, Modeling = behavior },
                WallSection wall => wall with { Id = id, Modeling = behavior },
                _ => throw new InvalidDataException("Deck sections require membrane behavior.")
            };
            var existing = definitions.ShellSections.SingleOrDefault(s => s.Id == id);
            if (existing == null)
            {
                definitions = definitions with { ShellSections = definitions.ShellSections.Add(derived) };
            }
            else if (existing != derived)
            {
                throw new InvalidDataException($"A different section already uses {id.Value}.");
            }
        }
        if (area is not FloorObject && Diaphragm != null)
        {
            throw new InvalidDataException("Only floors can assign a diaphragm to their corners.");
        }
        AreaObject changed = area is FloorObject floor ? floor with { Section = id, Diaphragm = Diaphragm }
            : area with { Section = id };
        return d with { Definitions = definitions, Areas = d.Areas.Replace(area, changed) };
    }
}

public sealed record AssignShellModifiers(ObjectId Member, double Membrane, double Bending) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignShellModifiers);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var area = Find(d.Areas);
        var updated = area with { MembraneScale = Membrane, BendingScale = Bending };
        return d with { Areas = d.Areas.Replace(area, updated) };
    }
}

public sealed record TrussEdit(Structure Replacement) : IModelCommand<Structure>
{
    public string Name => nameof(TrussEdit);

    public ValidationResult Validate(Structure document, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            Replacement.Check();
            return new([]);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException)
        {
            return new([new("MS1300", Severity.Error, new("Truss", Name), ex.Message)]);
        }
    }

    public Structure Apply(Structure document, CancellationToken token = default)
    {
        Validate(document, token).ThrowIfInvalid();
        return Replacement;
    }
}
