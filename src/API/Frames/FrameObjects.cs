using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.StructuralAPI;

public sealed class FrameObjects(Session session) : ObjectService<FrameObject>(session)
{
    protected override ImmutableArray<FrameObject> Items(PhysicalModel model) => model.Frames;

    public (ObjectId I, ObjectId J) GetPoints(ObjectId id)
    {
        var frame = Get(id);
        return (frame.I, frame.J);
    }

    public FrameSectionId GetSection(ObjectId id) => Get(id).Section;

    public FrameAssignments? GetAssignments(ObjectId id) => Get(id).Assignments;

    public void SetAssignments(ObjectId id, FrameAssignments settings, CancellationToken token = default) =>
        Apply(new AssignFrameSettings(id, settings), token);

    public void SetSection(ObjectId id, FrameSectionId section, CancellationToken token = default) =>
        Apply(new AssignSection(id, section), token);
}
